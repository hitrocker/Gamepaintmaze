const fs = require("node:fs");
const path = require("node:path");
const {
  initializeTestEnvironment,
  assertFails,
  assertSucceeds,
} = require("@firebase/rules-unit-testing");
const {
  deleteDoc,
  doc,
  getDoc,
  serverTimestamp,
  setDoc,
  updateDoc,
} = require("firebase/firestore");

describe("Paint Maze Firestore owner deletion", () => {
  let testEnv;
  const projectId = "paintmaze-rules-test";

  before(async () => {
    const rules = fs.readFileSync(
      path.resolve(__dirname, "../firestore.rules"),
      "utf8",
    );
    testEnv = await initializeTestEnvironment({
      projectId,
      firestore: { rules },
    });
  });

  after(async () => {
    await testEnv.cleanup();
  });

  beforeEach(async () => {
    await testEnv.clearFirestore();
  });

  async function seed(documentPath) {
    await testEnv.withSecurityRulesDisabled(async (context) => {
      await setDoc(doc(context.firestore(), documentPath), {
        highestLevel: 8,
        displayName: "Maze Player",
        reachedAt: new Date(),
        updatedAt: new Date(),
      });
    });
  }

  async function seedDaily(uid = "owner-user", dayId = "20260724") {
    const documentPath = `dailyScores/${dayId}_${uid}`;
    await testEnv.withSecurityRulesDisabled(async (context) => {
      await setDoc(doc(context.firestore(), documentPath), {
        dayId,
        userId: uid,
        elapsedMs: 6000,
        moveCount: 24,
        displayName: "Maze Player",
        submittedAt: new Date(),
        updatedAt: new Date(),
      });
    });
    return documentPath;
  }

  it("allows an authenticated owner to delete an allowed board entry", async () => {
    const entry = "leaderboards/easy/entries/owner-user";
    await seed(entry);
    const db = testEnv.authenticatedContext("owner-user").firestore();
    await assertSucceeds(deleteDoc(doc(db, entry)));
  });

  it("denies unauthenticated deletion", async () => {
    const entry = "leaderboards/medium/entries/owner-user";
    await seed(entry);
    const db = testEnv.unauthenticatedContext().firestore();
    await assertFails(deleteDoc(doc(db, entry)));
  });

  it("denies deletion of another user's entry", async () => {
    const entry = "leaderboards/hard/entries/owner-user";
    await seed(entry);
    const db = testEnv.authenticatedContext("different-user").firestore();
    await assertFails(deleteDoc(doc(db, entry)));
  });

  it("denies owner deletion on an unknown board", async () => {
    const entry = "leaderboards/not-a-board/entries/owner-user";
    await seed(entry);
    const db = testEnv.authenticatedContext("owner-user").firestore();
    await assertFails(deleteDoc(doc(db, entry)));
  });

  it("allows authenticated daily-score reads and rejects guest reads", async () => {
    const entry = await seedDaily();
    const signedIn = testEnv.authenticatedContext("reader").firestore();
    const guest = testEnv.unauthenticatedContext().firestore();

    await assertSucceeds(getDoc(doc(signedIn, entry)));
    await assertFails(getDoc(doc(guest, entry)));
  });

  it("allows an owner to create a valid daily score", async () => {
    const db = testEnv.authenticatedContext("owner-user").firestore();
    const entry = doc(db, "dailyScores/20260724_owner-user");

    await assertSucceeds(setDoc(entry, {
      dayId: "20260724",
      userId: "owner-user",
      elapsedMs: 5432,
      moveCount: 22,
      displayName: "Maze Player",
      submittedAt: serverTimestamp(),
      updatedAt: serverTimestamp(),
    }));
  });

  it("rejects another user's or malformed daily score", async () => {
    const db = testEnv.authenticatedContext("different-user").firestore();
    const otherEntry = doc(db, "dailyScores/20260724_owner-user");
    await assertFails(setDoc(otherEntry, {
      dayId: "20260724",
      userId: "owner-user",
      elapsedMs: 5432,
      moveCount: 22,
      displayName: "Maze Player",
      submittedAt: serverTimestamp(),
      updatedAt: serverTimestamp(),
    }));

    const ownEntry = doc(db, "dailyScores/20260724_different-user");
    await assertFails(setDoc(ownEntry, {
      dayId: "20260724",
      userId: "different-user",
      elapsedMs: 0,
      moveCount: 22,
      displayName: "Maze Player",
      submittedAt: serverTimestamp(),
      updatedAt: serverTimestamp(),
    }));
  });

  it("allows only time-first improvements to a daily score", async () => {
    const entry = await seedDaily();
    const db = testEnv.authenticatedContext("owner-user").firestore();
    const reference = doc(db, entry);

    await assertFails(updateDoc(reference, {
      elapsedMs: 7000,
      moveCount: 10,
      submittedAt: serverTimestamp(),
      updatedAt: serverTimestamp(),
    }));
    await assertSucceeds(updateDoc(reference, {
      elapsedMs: 5000,
      moveCount: 30,
      submittedAt: serverTimestamp(),
      updatedAt: serverTimestamp(),
    }));
    await assertSucceeds(updateDoc(reference, {
      elapsedMs: 5000,
      moveCount: 29,
      submittedAt: serverTimestamp(),
      updatedAt: serverTimestamp(),
    }));
  });

  it("allows only the daily-score owner to delete it", async () => {
    const entry = await seedDaily();
    const other = testEnv.authenticatedContext("different-user").firestore();
    const owner = testEnv.authenticatedContext("owner-user").firestore();

    await assertFails(deleteDoc(doc(other, entry)));
    await assertSucceeds(deleteDoc(doc(owner, entry)));
  });

  it("allows an owner to create and update a valid economy document", async () => {
    const db = testEnv.authenticatedContext("owner-user").firestore();
    const entry = doc(db, "users/owner-user");

    await assertSucceeds(setDoc(entry, {
      coins: 120,
      ownedSkinIds: ["classic"],
      equippedSkinId: "classic",
      dailyHintDayId: "20260725",
      dailyHintsUsed: 0,
      updatedAt: serverTimestamp(),
    }));
    await assertSucceeds(updateDoc(entry, {
      coins: 170,
      ownedSkinIds: ["classic", "gold"],
      equippedSkinId: "gold",
      dailyHintDayId: "20260725",
      dailyHintsUsed: 3,
      updatedAt: serverTimestamp(),
    }));
  });

  it("denies reading or writing another user's economy document", async () => {
    await testEnv.withSecurityRulesDisabled(async (context) => {
      await setDoc(doc(context.firestore(), "users/owner-user"), {
        coins: 10,
        ownedSkinIds: ["classic"],
        equippedSkinId: "classic",
        dailyHintDayId: "20260725",
        dailyHintsUsed: 0,
        updatedAt: new Date(),
      });
    });

    const other = testEnv.authenticatedContext("different-user").firestore();
    await assertFails(getDoc(doc(other, "users/owner-user")));
    await assertFails(setDoc(doc(other, "users/owner-user"), {
      coins: 999,
      ownedSkinIds: ["classic"],
      equippedSkinId: "classic",
      dailyHintDayId: "20260725",
      dailyHintsUsed: 0,
      updatedAt: serverTimestamp(),
    }));
  });

  it("rejects malformed economy documents", async () => {
    const db = testEnv.authenticatedContext("owner-user").firestore();
    const entry = doc(db, "users/owner-user");

    await assertFails(setDoc(entry, {
      coins: -1,
      ownedSkinIds: ["classic"],
      equippedSkinId: "classic",
      dailyHintDayId: "20260725",
      dailyHintsUsed: 0,
      updatedAt: serverTimestamp(),
    }));
    await assertFails(setDoc(entry, {
      coins: 10,
      ownedSkinIds: ["classic"],
      equippedSkinId: "classic",
      dailyHintDayId: "20260725",
      dailyHintsUsed: 0,
      extra: true,
      updatedAt: serverTimestamp(),
    }));
    await assertFails(setDoc(entry, {
      coins: 10,
      ownedSkinIds: ["classic"],
      equippedSkinId: "classic",
      dailyHintDayId: "2026-07-25",
      dailyHintsUsed: 0,
      updatedAt: serverTimestamp(),
    }));
    await assertFails(setDoc(entry, {
      coins: 10,
      ownedSkinIds: ["classic"],
      equippedSkinId: "classic",
      dailyHintDayId: "20260725",
      dailyHintsUsed: 4,
      updatedAt: serverTimestamp(),
    }));
  });

  function leaderboardEntry(level) {
    return {
      highestLevel: level,
      displayName: "Maze Player",
      reachedAt: serverTimestamp(),
      updatedAt: serverTimestamp(),
    };
  }

  it("caps a new leaderboard entry at level 50", async () => {
    const db = testEnv.authenticatedContext("owner-user").firestore();
    const entry = doc(db, "leaderboards/easy/entries/owner-user");
    await assertFails(setDoc(entry, leaderboardEntry(51)));
    await assertFails(setDoc(entry, leaderboardEntry(2000000000)));
    await assertSucceeds(setDoc(entry, leaderboardEntry(50)));
  });

  it("allows a leaderboard level to rise by at most 50 per write", async () => {
    const path = "leaderboards/hard/entries/owner-user";
    await seed(path); // highestLevel 8
    const db = testEnv.authenticatedContext("owner-user").firestore();
    const entry = doc(db, path);
    await assertFails(setDoc(entry, leaderboardEntry(59)));
    await assertSucceeds(setDoc(entry, leaderboardEntry(58)));
    await assertSucceeds(setDoc(entry, leaderboardEntry(108)));
    await assertFails(setDoc(entry, leaderboardEntry(100)));
  });

  it("rejects daily scores faster than 2 seconds", async () => {
    const db = testEnv.authenticatedContext("owner-user").firestore();
    const entry = doc(db, "dailyScores/20260724_owner-user");
    const score = (elapsedMs) => ({
      dayId: "20260724",
      userId: "owner-user",
      elapsedMs,
      moveCount: 22,
      displayName: "Maze Player",
      submittedAt: serverTimestamp(),
      updatedAt: serverTimestamp(),
    });
    await assertFails(setDoc(entry, score(1)));
    await assertFails(setDoc(entry, score(1999)));
    await assertSucceeds(setDoc(entry, score(2000)));
    await assertFails(setDoc(entry, score(1500)));
  });

  describe("coin ledger", () => {
    const eventId = "0123456789abcdef0123456789abcdef";
    const otherId = "fedcba9876543210fedcba9876543210";
    const event = (amount, kind) => ({
      amount,
      kind,
      createdAt: serverTimestamp(),
    });
    const ownerDb = () => testEnv.authenticatedContext("owner-user").firestore();
    const eventDoc = (db, id, uid = "owner-user") =>
      doc(db, `users/${uid}/coinEvents/${id}`);

    it("accepts earns up to 50 and rejects larger or unknown kinds", async () => {
      const db = ownerDb();
      await assertSucceeds(setDoc(eventDoc(db, eventId), event(50, "podium")));
      await assertSucceeds(setDoc(eventDoc(db, otherId), event(5, "campaign")));
      const third = "1111111111111111aaaaaaaaaaaaaaaa";
      await assertFails(setDoc(eventDoc(db, third), event(51, "podium")));
      await assertFails(setDoc(eventDoc(db, third), event(0, "campaign")));
      await assertFails(setDoc(eventDoc(db, third), event(10, "adjust")));
      await assertFails(setDoc(eventDoc(db, third), event(10, "skin")));
      await assertFails(setDoc(eventDoc(db, third), event(10.5, "campaign")));
    });

    it("accepts spends down to -500 only for hint and skin", async () => {
      const db = ownerDb();
      await assertSucceeds(setDoc(eventDoc(db, eventId), event(-500, "skin")));
      await assertSucceeds(setDoc(eventDoc(db, otherId), event(-50, "hint")));
      const third = "2222222222222222bbbbbbbbbbbbbbbb";
      await assertFails(setDoc(eventDoc(db, third), event(-501, "skin")));
      await assertFails(setDoc(eventDoc(db, third), event(-10, "campaign")));
    });

    it("allows exactly one opening event", async () => {
      const db = ownerDb();
      await assertFails(setDoc(eventDoc(db, "opening"), event(-1, "opening")));
      await assertFails(setDoc(eventDoc(db, "opening"), event(10, "campaign")));
      await assertSucceeds(setDoc(eventDoc(db, "opening"), event(1234, "opening")));
      await assertFails(setDoc(eventDoc(db, "opening"), event(99999, "opening")));
    });

    it("makes events append-only", async () => {
      const db = ownerDb();
      const ref = eventDoc(db, eventId);
      await assertSucceeds(setDoc(ref, event(-500, "skin")));
      await assertFails(setDoc(ref, event(-1, "skin")));
      await assertFails(updateDoc(ref, { amount: -1 }));
    });

    it("rejects bad ids, extra fields and client timestamps", async () => {
      const db = ownerDb();
      await assertFails(setDoc(eventDoc(db, "not-a-guid"), event(5, "campaign")));
      await assertFails(setDoc(eventDoc(db, eventId), {
        ...event(5, "campaign"),
        extra: true,
      }));
      await assertFails(setDoc(eventDoc(db, eventId), {
        amount: 5,
        kind: "campaign",
        createdAt: new Date(0),
      }));
    });

    it("limits reads, writes and deletes to the owner", async () => {
      await testEnv.withSecurityRulesDisabled(async (context) => {
        await setDoc(eventDoc(context.firestore(), eventId), {
          amount: 5,
          kind: "campaign",
          createdAt: new Date(),
        });
      });
      const other = testEnv.authenticatedContext("different-user").firestore();
      await assertFails(getDoc(eventDoc(other, eventId)));
      await assertFails(setDoc(eventDoc(other, otherId), event(5, "campaign")));
      await assertFails(deleteDoc(eventDoc(other, eventId)));
      const owner = ownerDb();
      await assertSucceeds(getDoc(eventDoc(owner, eventId)));
      await assertSucceeds(deleteDoc(eventDoc(owner, eventId)));
    });
  });
});
