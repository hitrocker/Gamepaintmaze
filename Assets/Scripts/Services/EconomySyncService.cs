using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Firebase.Auth;
using Firebase.Extensions;
using Firebase.Firestore;
using UnityEngine;

namespace PaintMaze.Services
{
    /// <summary>
    /// Syncs cosmetic economy state to Firestore <c>users/{uid}</c>. Coins sync
    /// as an append-only event ledger in <c>users/{uid}/coinEvents</c>; the
    /// <c>coins</c> field on the user document is only a cache for older app
    /// versions and the one-time opening balance.
    /// </summary>
    public sealed class EconomySyncService : MonoBehaviour
    {
        private const string CollectionName = "users";
        private const string CoinEventsName = "coinEvents";
        private const int DeleteBatchSize = 400;

        public event Action EconomyApplied;

        private FirebaseService _firebase;
        private AuthService _auth;
        private FirebaseFirestore _db;
        private int _generation;
        private bool _pushQueued;
        private bool _loadsDeferred;
        private string _pendingUserId;
        private readonly HashSet<string> _uploadedThisSession = new(StringComparer.Ordinal);
        // The pre-ledger "coins" value read from users/{uid}. It is written back
        // unchanged (never the live balance) so it can only ever seed the opening
        // event and can't double-count earnings already in the ledger.
        private readonly Dictionary<string, int> _legacyDocCoins = new(StringComparer.Ordinal);

        public bool IsReady => _db != null && _auth?.CurrentUser != null;
        public bool IsSuspended { get; private set; }

        public void Init(FirebaseService firebase, AuthService auth)
        {
            _firebase = firebase;
            _auth = auth;
            _firebase.Ready += BindFirestore;
            _auth.UserChanged += HandleUserChanged;
            if (_firebase.IsReady) BindFirestore();
        }

        public void Suspend()
        {
            IsSuspended = true;
            _generation++;
            _pushQueued = false;
            _pendingUserId = null;
        }

        public void Resume()
        {
            IsSuspended = false;
            FirebaseUser user = _auth?.CurrentUser;
            if (user != null) LoadAndMerge(user.UserId);
        }

        public void DeferLoads()
        {
            _loadsDeferred = true;
            _generation++;
        }

        public void AllowLoads()
        {
            _loadsDeferred = false;
        }

        public void LoadAndMerge(string userId = null)
        {
            if (IsSuspended || _loadsDeferred) return;
            string uid = string.IsNullOrWhiteSpace(userId)
                ? _auth?.CurrentUser?.UserId
                : userId.Trim();
            if (string.IsNullOrEmpty(uid)) return;
            if (_db == null)
            {
                _pendingUserId = uid;
                return;
            }

            _pendingUserId = null;
            int generation = ++_generation;
            DocumentReference reference = UserReference(uid);
            reference.GetSnapshotAsync(Source.Server)
                .ContinueWithOnMainThread(docTask =>
                {
                    if (generation != _generation || IsSuspended || _loadsDeferred) return;
                    if (_auth.CurrentUser?.UserId != uid) return;

                    if (docTask.IsCanceled || docTask.IsFaulted)
                    {
                        Debug.LogWarning(
                            "[Economy] Load deferred: " +
                            docTask.Exception?.GetBaseException().Message);
                        return;
                    }

                    CoinLedger before = SaveService.LoadLedger(uid);
                    CoinEventsQuery(uid, before.QueryFromMs)
                        .GetSnapshotAsync(Source.Server)
                        .ContinueWithOnMainThread(eventsTask =>
                        {
                            if (generation != _generation || IsSuspended || _loadsDeferred) return;
                            if (_auth.CurrentUser?.UserId != uid) return;

                            if (eventsTask.IsCanceled || eventsTask.IsFaulted)
                            {
                                Debug.LogWarning(
                                    "[Economy] Coin events load deferred: " +
                                    eventsTask.Exception?.GetBaseException().Message);
                                return;
                            }

                            ApplyRemote(uid, docTask.Result, eventsTask.Result);
                        });
                });
        }

        private void ApplyRemote(string uid, DocumentSnapshot doc, QuerySnapshot events)
        {
            SaveService.SetProgressOwner(uid);
            EconomySnapshot remote = FromDocument(doc);
            _legacyDocCoins[uid] = remote?.Coins ?? 0;

            CoinLedger ledger = SaveService.LoadLedger(uid);
            ledger.ApplyRemote(events.Documents.Select(FromEventDocument));
            // Before the ledger existed the balance lived on the user document;
            // it seeds the opening only until the cloud has an opening event.
            if (remote != null) ledger.OfferOpening(remote.Coins);
            SaveService.SaveLedger(uid, ledger);

            EconomySnapshot local = SaveService.CaptureEconomyForOwner(uid);
            EconomySnapshot merged = EconomySnapshot.MergeMax(local, remote);
            // Coins are owned by the ledger; only skins and hints merge here.
            merged.Coins = local.Coins;
            SaveService.ApplyEconomy(uid, merged, mergeWithExisting: false);
            EconomyApplied?.Invoke();
            UploadPendingEvents(uid, includeOpening: true);
            PushLocal(uid);
        }

        private void UploadPendingEvents(string uid, bool includeOpening)
        {
            if (_db == null || string.IsNullOrEmpty(uid)) return;
            CoinLedger ledger = SaveService.LoadLedger(uid);
            foreach (CoinLedgerEvent e in ledger.Uploadable(includeOpening).ToList())
            {
                string key = uid + "/" + e.id;
                if (_uploadedThisSession.Contains(key)) continue;
                _uploadedThisSession.Add(key);
                var data = new Dictionary<string, object>
                {
                    ["amount"] = e.amount,
                    ["kind"] = e.kind,
                    ["createdAt"] = FieldValue.ServerTimestamp
                };
                CoinEvents(uid).Document(e.id).SetAsync(data)
                    .ContinueWithOnMainThread(task =>
                    {
                        if (!task.IsCanceled && !task.IsFaulted) return;
                        // A rejected create usually means the event already
                        // exists; the next load confirms it. Otherwise retry then.
                        _uploadedThisSession.Remove(key);
                        Debug.LogWarning(
                            "[Economy] Coin event upload deferred: " +
                            task.Exception?.GetBaseException().Message);
                    });
            }
        }

        public void PushLocal(string userId = null)
        {
            if (IsSuspended || _loadsDeferred) return;
            string uid = string.IsNullOrWhiteSpace(userId)
                ? _auth?.CurrentUser?.UserId
                : userId.Trim();
            if (string.IsNullOrEmpty(uid)) return;
            if (_db == null)
            {
                _pushQueued = true;
                _pendingUserId = uid;
                return;
            }

            UploadPendingEvents(uid, includeOpening: false);
            // Until the user document has been read, its legacy coins value is
            // unknown; the load that follows sign-in pushes the document.
            if (!_legacyDocCoins.TryGetValue(uid, out int legacyCoins)) return;
            EconomySnapshot economy = SaveService.CaptureEconomyForOwner(uid);
            string hintDayId = SaveService.NormalizeDayId(economy.DailyHintDayId);
            if (string.IsNullOrEmpty(hintDayId))
                hintDayId = DailyPuzzleService.DayId(DateTime.UtcNow);
            var data = new Dictionary<string, object>
            {
                ["coins"] = legacyCoins,
                ["ownedSkinIds"] = economy.OwnedSkinIds.ToList(),
                ["equippedSkinId"] = economy.EquippedSkinId ?? SaveService.DefaultSkinId,
                ["dailyHintDayId"] = hintDayId,
                ["dailyHintsUsed"] = economy.DailyHintsUsed,
                ["updatedAt"] = FieldValue.ServerTimestamp
            };

            UserReference(uid).SetAsync(data)
                .ContinueWithOnMainThread(task =>
                {
                    if (task.IsCanceled || task.IsFaulted)
                    {
                        Debug.LogWarning(
                            "[Economy] Push deferred: " +
                            task.Exception?.GetBaseException().Message);
                        _pushQueued = true;
                    }
                });
        }

        public void DeleteOwn(string uid, Action<bool, string> callback)
        {
            if (_db == null || string.IsNullOrEmpty(uid))
            {
                callback?.Invoke(false, "Cloud economy is unavailable.");
                return;
            }

            const string failure =
                "Could not remove cloud economy. Check your connection and try again.";
            UserReference(uid).DeleteAsync()
                .ContinueWithOnMainThread(task =>
                {
                    if (task.IsCanceled || task.IsFaulted)
                    {
                        callback?.Invoke(false, failure);
                        return;
                    }

                    DeleteCoinEvents(uid, ok => callback?.Invoke(ok, ok ? null : failure));
                });
        }

        private void DeleteCoinEvents(string uid, Action<bool> done)
        {
            CoinEvents(uid).Limit(DeleteBatchSize).GetSnapshotAsync(Source.Server)
                .ContinueWithOnMainThread(task =>
                {
                    if (task.IsCanceled || task.IsFaulted)
                    {
                        done(false);
                        return;
                    }

                    List<DocumentSnapshot> docs = task.Result.Documents.ToList();
                    if (docs.Count == 0)
                    {
                        done(true);
                        return;
                    }

                    WriteBatch batch = _db.StartBatch();
                    foreach (DocumentSnapshot doc in docs) batch.Delete(doc.Reference);
                    batch.CommitAsync().ContinueWithOnMainThread(commit =>
                    {
                        if (commit.IsCanceled || commit.IsFaulted)
                        {
                            done(false);
                            return;
                        }
                        DeleteCoinEvents(uid, done);
                    });
                });
        }

        private void HandleUserChanged(FirebaseUser user)
        {
            if (IsSuspended || _loadsDeferred) return;
            if (user == null)
            {
                _pendingUserId = null;
                _pushQueued = false;
                _generation++;
                return;
            }

            LoadAndMerge(user.UserId);
        }

        private void BindFirestore()
        {
            if (_firebase?.Firestore == null) return;
            _db = _firebase.Firestore;
            if (_loadsDeferred) return;
            if (!string.IsNullOrEmpty(_pendingUserId))
            {
                string uid = _pendingUserId;
                bool push = _pushQueued;
                _pushQueued = false;
                LoadAndMerge(uid);
                if (push) PushLocal(uid);
            }
            else if (_auth?.CurrentUser != null)
            {
                LoadAndMerge(_auth.CurrentUser.UserId);
            }
        }

        private DocumentReference UserReference(string uid) =>
            _db.Collection(CollectionName).Document(uid);

        private CollectionReference CoinEvents(string uid) =>
            UserReference(uid).Collection(CoinEventsName);

        private Query CoinEventsQuery(string uid, long fromMs)
        {
            Query query = CoinEvents(uid);
            if (fromMs > 0)
                query = query.WhereGreaterThanOrEqualTo(
                    "createdAt",
                    Timestamp.FromDateTime(
                        DateTimeOffset.FromUnixTimeMilliseconds(fromMs).UtcDateTime));
            return query.OrderBy("createdAt");
        }

        private static CoinLedgerEvent FromEventDocument(DocumentSnapshot doc)
        {
            if (doc == null || !doc.Exists) return null;
            int amount = 0;
            if (doc.TryGetValue("amount", out long amountLong))
                amount = (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, amountLong));
            string kind = doc.TryGetValue("kind", out string rawKind) ? rawKind : string.Empty;
            long createdAtMs = 0;
            if (doc.TryGetValue("createdAt", out Timestamp createdAt))
                createdAtMs = new DateTimeOffset(
                    DateTime.SpecifyKind(createdAt.ToDateTime(), DateTimeKind.Utc))
                    .ToUnixTimeMilliseconds();
            return new CoinLedgerEvent
            {
                id = doc.Id,
                amount = amount,
                kind = kind,
                createdAtMs = createdAtMs
            };
        }

        private static EconomySnapshot FromDocument(DocumentSnapshot snapshot)
        {
            if (snapshot == null || !snapshot.Exists)
                return null;

            int coins = 0;
            if (snapshot.TryGetValue("coins", out long coinsLong))
                coins = (int)Mathf.Clamp(coinsLong, 0, SaveService.MaxCoins);
            else if (snapshot.TryGetValue("coins", out int coinsInt))
                coins = Mathf.Clamp(coinsInt, 0, SaveService.MaxCoins);

            var owned = new List<string> { SaveService.DefaultSkinId };
            if (snapshot.TryGetValue("ownedSkinIds", out object rawOwned) &&
                rawOwned is IEnumerable rawList)
            {
                foreach (object item in rawList)
                {
                    string skinId = item as string;
                    if (!string.IsNullOrWhiteSpace(skinId))
                        owned.Add(skinId.Trim());
                }
            }

            string equipped = SaveService.DefaultSkinId;
            if (snapshot.TryGetValue("equippedSkinId", out string equippedRaw) &&
                !string.IsNullOrWhiteSpace(equippedRaw))
                equipped = equippedRaw.Trim();

            string hintDayId = string.Empty;
            if (snapshot.TryGetValue("dailyHintDayId", out string hintDayRaw))
                hintDayId = SaveService.NormalizeDayId(hintDayRaw);

            int hintsUsed = 0;
            if (snapshot.TryGetValue("dailyHintsUsed", out long hintsUsedLong))
                hintsUsed = (int)Mathf.Clamp(hintsUsedLong, 0, 3);
            else if (snapshot.TryGetValue("dailyHintsUsed", out int hintsUsedInt))
                hintsUsed = Mathf.Clamp(hintsUsedInt, 0, 3);

            return new EconomySnapshot
            {
                Coins = coins,
                OwnedSkinIds = owned,
                EquippedSkinId = equipped,
                DailyHintDayId = hintDayId,
                DailyHintsUsed = hintsUsed
            };
        }

        private void OnDestroy()
        {
            if (_firebase != null) _firebase.Ready -= BindFirestore;
            if (_auth != null) _auth.UserChanged -= HandleUserChanged;
        }
    }
}
