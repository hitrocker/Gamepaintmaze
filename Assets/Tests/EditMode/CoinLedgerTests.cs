using System.Linq;
using NUnit.Framework;
using PaintMaze.Services;

namespace PaintMaze.Tests
{
    public class CoinLedgerTests
    {
        [SetUp]
        public void SetUp()
        {
            SaveService.SetProgressOwner(null);
            EditModeTestSupport.ClearPlayerPrefs();
        }

        [TearDown]
        public void TearDown()
        {
            SaveService.SetProgressOwner(null);
            EditModeTestSupport.ClearPlayerPrefs();
        }

        private static CoinLedgerEvent Remote(string id, int amount, long atMs, string kind = "campaign") =>
            new() { id = id, amount = amount, kind = kind, createdAtMs = atMs };

        [Test]
        public void SpendSurvivesSyncWithOlderHigherCloudBalance()
        {
            // Cloud knows opening 100 + earn 50 = 150.
            CoinLedger device = CoinLedger.CreateWithOpening(100);
            device.ApplyRemote(new[]
            {
                Remote(CoinLedger.OpeningId, 100, 1_000, CoinLedger.KindOpening),
                Remote("earn1", 50, 2_000)
            });
            Assert.AreEqual(150, device.Balance);

            // Spend 100 locally; the old 150 balance must not come back.
            CoinLedgerEvent spend = device.Record(-100, CoinLedger.KindSkin);
            Assert.AreEqual(50, device.Balance);

            // Later sync: nothing new remotely, cloud user doc still says 150.
            device.ApplyRemote(Enumerable.Empty<CoinLedgerEvent>());
            Assert.IsFalse(device.OfferOpening(150));
            Assert.AreEqual(50, device.Balance);

            // Once the spend is uploaded and fetched it is counted exactly once.
            device.ApplyRemote(new[] { Remote(spend.id, -100, 3_000, CoinLedger.KindSkin) });
            Assert.AreEqual(50, device.Balance);
            Assert.AreEqual(0, device.Pending.Count);
        }

        [Test]
        public void TwoDevicesOfflineSpendsAndEarnsAddUp()
        {
            CoinLedgerEvent[] shared =
            {
                Remote(CoinLedger.OpeningId, 200, 1_000, CoinLedger.KindOpening)
            };
            CoinLedger a = CoinLedger.CreateWithOpening(200);
            CoinLedger b = CoinLedger.CreateWithOpening(200);
            a.ApplyRemote(shared);
            b.ApplyRemote(shared);

            CoinLedgerEvent aSpend = a.Record(-50, CoinLedger.KindHint);
            CoinLedgerEvent bEarn = b.Record(20, CoinLedger.KindCampaign);

            var cloud = new[]
            {
                Remote(aSpend.id, -50, 5_000, CoinLedger.KindHint),
                Remote(bEarn.id, 20, 6_000)
            };
            a.ApplyRemote(cloud);
            b.ApplyRemote(cloud);
            Assert.AreEqual(170, a.Balance);
            Assert.AreEqual(170, b.Balance);
        }

        [Test]
        public void ReQueriedEventsInsideWindowAreNotCountedTwice()
        {
            CoinLedger ledger = CoinLedger.CreateWithOpening(0);
            CoinLedgerEvent[] batch =
            {
                Remote(CoinLedger.OpeningId, 0, 1_000, CoinLedger.KindOpening),
                // Both inside the re-query window of the newest event.
                Remote("e1", 10, 199_900_000),
                Remote("e2", 20, 200_000_000)
            };
            ledger.ApplyRemote(batch);
            ledger.ApplyRemote(batch.Skip(1));
            Assert.AreEqual(30, ledger.Balance);
            Assert.AreEqual(200_000_000 - CoinLedger.RequeryWindowMs, ledger.QueryFromMs);
        }

        [Test]
        public void OpeningTakesMaxOfLocalAndCloudUntilConfirmed()
        {
            CoinLedger ledger = CoinLedger.CreateWithOpening(80);
            ledger.Record(10, CoinLedger.KindCampaign);
            Assert.IsTrue(ledger.OfferOpening(120));
            Assert.AreEqual(130, ledger.Balance);
            Assert.AreEqual(120, ledger.Uploadable(true).Single(e => e.id == CoinLedger.OpeningId).amount);
            Assert.IsFalse(ledger.Uploadable(false).Any(e => e.id == CoinLedger.OpeningId));

            // Another device won the race with a different opening; it replaces ours.
            ledger.ApplyRemote(new[] { Remote(CoinLedger.OpeningId, 100, 1_000, CoinLedger.KindOpening) });
            Assert.IsTrue(ledger.OpeningConfirmed);
            Assert.AreEqual(110, ledger.Balance);
        }

        [Test]
        public void RaiseAfterConfirmedOpeningUsesCappedCarryEvents()
        {
            CoinLedger ledger = CoinLedger.CreateWithOpening(0);
            ledger.ApplyRemote(new[] { Remote(CoinLedger.OpeningId, 10, 1_000, CoinLedger.KindOpening) });
            ledger.RaiseBalanceTo(130);
            Assert.AreEqual(130, ledger.Balance);
            Assert.IsTrue(ledger.Pending.All(e =>
                e.kind == CoinLedger.KindCarry &&
                e.amount > 0 && e.amount <= CoinLedger.MaxEarnPerEvent));
        }

        [Test]
        public void AdjustEventsAreNeverUploaded()
        {
            CoinLedger ledger = CoinLedger.CreateWithOpening(0);
            ledger.Record(700, CoinLedger.KindAdjust);
            Assert.AreEqual(700, ledger.Balance);
            Assert.IsFalse(ledger.Uploadable(true).Any(e => e.kind == CoinLedger.KindAdjust));
        }

        [Test]
        public void SerializeRoundTripsState()
        {
            CoinLedger ledger = CoinLedger.CreateWithOpening(40);
            ledger.ApplyRemote(new[] { Remote(CoinLedger.OpeningId, 40, 9_000, CoinLedger.KindOpening) });
            ledger.Record(-30, CoinLedger.KindHint);
            CoinLedger copy = CoinLedger.Parse(ledger.Serialize());
            Assert.AreEqual(10, copy.Balance);
            Assert.IsTrue(copy.OpeningConfirmed);
            Assert.AreEqual(9_000, copy.CursorMs);
            Assert.AreEqual(1, copy.Pending.Count);
        }

        [Test]
        public void SaveService_ExistingOwnerBalanceBecomesOpening()
        {
            SaveService.SetProgressOwner("legacy-user");
            // Simulate a pre-ledger install that only stored the number.
            UnityEngine.PlayerPrefs.DeleteKey("pm_user_legacy-user_coin_ledger");
            UnityEngine.PlayerPrefs.SetInt("pm_user_legacy-user_coins", 260);
            Assert.AreEqual(260, SaveService.Coins);
            Assert.IsTrue(SaveService.TrySpendCoins(50, CoinLedger.KindHint));
            Assert.AreEqual(210, SaveService.Coins);

            CoinLedger ledger = SaveService.LoadLedger("legacy-user");
            Assert.AreEqual(260, ledger.Pending.Single(e => e.id == CoinLedger.OpeningId).amount);
            Assert.AreEqual(-50, ledger.Pending.Single(e => e.kind == CoinLedger.KindHint).amount);
        }

        [Test]
        public void SaveService_ApplyEconomyNeverLowersOwnerCoins()
        {
            SaveService.SetProgressOwner("u1");
            SaveService.AddCoins(40, CoinLedger.KindCampaign);
            SaveService.ApplyEconomy("u1", new EconomySnapshot { Coins = 10 }, mergeWithExisting: false);
            Assert.AreEqual(40, SaveService.Coins);
        }
    }
}
