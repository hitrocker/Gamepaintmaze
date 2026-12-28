using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PaintMaze.Services
{
    /// <summary>
    /// One coin change. Earn events are positive, spend events negative.
    /// The id is unique per event so every device can merge the same history
    /// without counting an event twice.
    /// </summary>
    [Serializable]
    public sealed class CoinLedgerEvent
    {
        public string id;
        public int amount;
        public string kind;
        public long createdAtMs;
    }

    /// <summary>
    /// Event-sourced coin balance for one account. The balance is the sum of
    /// every event, so a spend on one device can never be undone by a merge with
    /// an older balance from another device.
    ///
    /// Events confirmed by the cloud are folded into <see cref="Confirmed"/>; only
    /// ids inside the re-query window are kept so storage stays small. Local
    /// events not yet seen in the cloud stay in <see cref="Pending"/>.
    /// </summary>
    [Serializable]
    public sealed class CoinLedger
    {
        public const string OpeningId = "opening";
        public const string KindOpening = "opening";
        public const string KindCampaign = "campaign";
        public const string KindDailyBase = "dailyBase";
        public const string KindPodium = "podium";
        public const string KindCarry = "carry";
        public const string KindHint = "hint";
        public const string KindSkin = "skin";
        /// <summary>Local-only debug/test adjustment; never uploaded.</summary>
        public const string KindAdjust = "adjust";

        /// <summary>Largest single earn event the Firestore rules accept.</summary>
        public const int MaxEarnPerEvent = 50;
        /// <summary>Largest single spend event the Firestore rules accept.</summary>
        public const int MaxSpendPerEvent = 500;
        /// <summary>
        /// Re-query overlap so events committed close to the cursor are never
        /// missed; duplicates inside the window are dropped by id.
        /// </summary>
        public const long RequeryWindowMs = 10 * 60 * 1000;

        public long confirmed;
        public long cursorMs;
        public bool openingConfirmed;
        public List<CoinLedgerEvent> pending = new();
        public List<string> recentIds = new();
        public List<long> recentAtMs = new();

        public long Confirmed => confirmed;
        public long CursorMs => cursorMs;
        public bool OpeningConfirmed => openingConfirmed;
        public IReadOnlyList<CoinLedgerEvent> Pending => pending;

        public int Balance
        {
            get
            {
                long total = confirmed;
                foreach (CoinLedgerEvent e in pending) total += e.amount;
                return (int)Math.Max(0, Math.Min(total, SaveService.MaxCoins));
            }
        }

        public static CoinLedger CreateWithOpening(int openingAmount)
        {
            var ledger = new CoinLedger();
            ledger.pending.Add(new CoinLedgerEvent
            {
                id = OpeningId,
                kind = KindOpening,
                amount = Mathf.Clamp(openingAmount, 0, SaveService.MaxCoins)
            });
            return ledger;
        }

        public CoinLedgerEvent Record(int amount, string kind)
        {
            if (amount == 0) return null;
            var e = new CoinLedgerEvent
            {
                id = NewEventId(),
                amount = amount,
                kind = string.IsNullOrEmpty(kind) ? KindAdjust : kind
            };
            pending.Add(e);
            return e;
        }

        /// <summary>
        /// Before the cloud has an opening event, raises the local opening
        /// candidate to at least <paramref name="amount"/> (the pre-ledger
        /// balance is the max of every copy, as before). Ignored once the
        /// cloud opening is known.
        /// </summary>
        public bool OfferOpening(int amount)
        {
            if (openingConfirmed) return false;
            amount = Mathf.Clamp(amount, 0, SaveService.MaxCoins);
            CoinLedgerEvent opening = pending.FirstOrDefault(e => e.id == OpeningId);
            if (opening == null)
            {
                pending.Insert(0, new CoinLedgerEvent
                {
                    id = OpeningId,
                    kind = KindOpening,
                    amount = amount
                });
                return true;
            }

            if (amount <= opening.amount) return false;
            opening.amount = amount;
            return true;
        }

        /// <summary>
        /// Raises the balance to at least <paramref name="target"/>. Uses the
        /// opening while it is still local; afterwards adds carry events no
        /// larger than the per-event earn cap.
        /// </summary>
        public void RaiseBalanceTo(int target)
        {
            target = Mathf.Clamp(target, 0, SaveService.MaxCoins);
            int missing = target - Balance;
            if (missing <= 0) return;
            if (!openingConfirmed)
            {
                CoinLedgerEvent opening = pending.FirstOrDefault(e => e.id == OpeningId);
                if (opening == null) OfferOpening(missing);
                else opening.amount = Mathf.Clamp(
                    opening.amount + missing, 0, SaveService.MaxCoins);
                return;
            }

            while (missing > 0)
            {
                int chunk = Math.Min(missing, MaxEarnPerEvent);
                Record(chunk, KindCarry);
                missing -= chunk;
            }
        }

        /// <summary>
        /// Folds cloud events into the confirmed total. Events already counted
        /// (by id within the window) are skipped; a matching pending event is
        /// removed because the cloud copy now counts it. A cloud opening always
        /// replaces the local candidate.
        /// </summary>
        public void ApplyRemote(IEnumerable<CoinLedgerEvent> remoteEvents)
        {
            if (remoteEvents == null) return;
            var known = new HashSet<string>(recentIds, StringComparer.Ordinal);
            long newCursor = cursorMs;
            foreach (CoinLedgerEvent e in remoteEvents
                         .Where(e => e != null && !string.IsNullOrEmpty(e.id))
                         .OrderBy(e => e.createdAtMs))
            {
                if (known.Contains(e.id)) continue;
                known.Add(e.id);
                confirmed += e.amount;
                recentIds.Add(e.id);
                recentAtMs.Add(e.createdAtMs);
                pending.RemoveAll(p => p.id == e.id);
                if (e.id == OpeningId) openingConfirmed = true;
                if (e.createdAtMs > newCursor) newCursor = e.createdAtMs;
            }

            cursorMs = newCursor;
            PruneRecent();
        }

        /// <summary>Lower bound for the next cloud query, or 0 for a full fetch.</summary>
        public long QueryFromMs => cursorMs <= 0 ? 0 : Math.Max(0, cursorMs - RequeryWindowMs);

        public IEnumerable<CoinLedgerEvent> Uploadable(bool includeOpening)
        {
            foreach (CoinLedgerEvent e in pending)
            {
                if (e.kind == KindAdjust) continue;
                if (e.id == OpeningId && (!includeOpening || openingConfirmed)) continue;
                yield return e;
            }
        }

        public string Serialize() => JsonUtility.ToJson(this);

        public static CoinLedger Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                CoinLedger ledger = JsonUtility.FromJson<CoinLedger>(json);
                if (ledger == null) return null;
                ledger.pending ??= new List<CoinLedgerEvent>();
                ledger.recentIds ??= new List<string>();
                ledger.recentAtMs ??= new List<long>();
                if (ledger.recentAtMs.Count != ledger.recentIds.Count)
                {
                    ledger.recentIds.Clear();
                    ledger.recentAtMs.Clear();
                }
                return ledger;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private void PruneRecent()
        {
            long keepFrom = QueryFromMs;
            for (int i = recentIds.Count - 1; i >= 0; i--)
            {
                if (recentIds[i] == OpeningId) continue;
                if (recentAtMs[i] < keepFrom)
                {
                    recentIds.RemoveAt(i);
                    recentAtMs.RemoveAt(i);
                }
            }
        }

        private static string NewEventId() => Guid.NewGuid().ToString("N");
    }
}
