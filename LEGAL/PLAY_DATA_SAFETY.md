# Google Play Data Safety Checklist

This checklist describes the version 1.5 implementation (December 28, 2026), which adds Google Analytics for Firebase events, Firebase Crashlytics, a coin-history ledger, local daily reminders, and the Play in-app review prompt. Re-check the final Android App Bundle and every enabled Firebase Console product immediately before submission. Google Play definitions and Firebase behavior can change.

## Initial declarations

- **Does the app collect or share required user data types?** Yes—data is transmitted from the device to Firebase.
- **Is all collected user data encrypted in transit?** Yes, Firebase SDK traffic uses HTTPS/TLS.
- **Can users request data deletion?** Yes—in-app through **Account → Delete Account**, and through the public deletion-request page.
- **Public privacy policy URL:** `https://hitrocker.github.io/paintmaze/privacy.html`
- **Account deletion URL:** `https://hitrocker.github.io/paintmaze/account-deletion.html`

## Personal info

### Name

- **Collected:** Yes. The player may provide a public display name or alias.
- **Shared:** Do not mark as third-party sharing solely for Firebase acting as a service provider. The name is intentionally displayed to authenticated leaderboard users; verify whether the current Play Console wording treats this user-initiated public disclosure as exempt.
- **Purpose:** App functionality and account management.
- **Required or optional:** Optional.
- **Ephemeral:** No.

### Email address

- **Collected:** Yes, only when the player creates or uses an email/password account or Google supplies an email to Firebase Authentication.
- **Shared:** No under the service-provider exception; verify the final provider configuration.
- **Purpose:** App functionality and account management.
- **Required or optional:** Optional because guest play is supported.
- **Ephemeral:** No.

### User IDs

- **Collected:** Yes. Firebase creates a UID for anonymous and registered accounts.
- **Shared:** No under the service-provider exception.
- **Purpose:** App functionality, account management, fraud prevention/security.
- **Required or optional:** Required by the current Home-first Firebase session design.
- **Ephemeral:** No.

Do not select address, phone number, race/ethnicity, political or religious beliefs, sexual orientation, or other personal-info categories unless future features add them.

## App activity

### Other user-generated content / gameplay progress

- **Collected:** Yes. Public display name, highest completed level per difficulty, daily-puzzle best time and move count, UTC puzzle day, and score/update timestamps are stored in Cloud Firestore. Private to the account: coin-change history (amount, reason, server time), owned/equipped ball skins, and daily hint usage.
- **Shared:** Treat the leaderboard display as user-visible disclosure. Verify the exact Play Console exemption language during submission; if uncertain, disclose sharing conservatively.
- **Purpose:** App functionality.
- **Required or optional:** Progress upload occurs automatically under the current architecture.
- **Ephemeral:** No.

### App interactions

- **Collected:** Yes. Google Analytics for Firebase records level start/complete/restart/quit (difficulty, level, moves, seconds), hint use, coins earned/spent, skin purchases, and review-prompt display.
- **Shared:** No under the service-provider exception. Advertising-ID collection is disabled and no Google Ads / AdMob / BigQuery export links are configured; re-check before submission.
- **Purpose:** Analytics.
- **Required or optional:** Required (there is no in-app opt-out in version 1.5).
- **Ephemeral:** No.

## Device or other IDs

- **Collected:** Yes. Google Analytics for Firebase uses the app-instance ID; Crashlytics uses a Crashlytics installation UUID.
- **Shared:** No under the service-provider exception.
- **Purpose:** Analytics and app functionality (crash diagnosis).
- **Required or optional:** Required.
- **Ephemeral:** No.

## App info and performance

### Crash logs

- **Collected:** Yes, through Firebase Crashlytics (stack traces and crash time).
- **Shared:** No under the service-provider exception.
- **Purpose:** App functionality (diagnosing and fixing crashes).
- **Required or optional:** Required.
- **Ephemeral:** No (kept 90 days).

### Diagnostics

- **Collected:** Yes. Crashlytics reports device model, OS/app version, free memory/disk, and orientation; Analytics records device and app information.
- **Shared:** No under the service-provider exception.
- **Purpose:** App functionality and analytics.
- **Required or optional:** Required.
- **Ephemeral:** No.

## Notifications and reviews (no data collected)

- Daily reminders are local notifications scheduled on the device; no push token or FCM registration is used, so nothing is collected for them.
- The in-app review card is run by Google Play; the app receives no rating or review content.

## Data types currently not requested

Unless the implementation changes, do not select:

- precise or approximate location requested by the app;
- contacts;
- photos or videos;
- audio files or voice recordings;
- files and documents;
- calendar;
- health and fitness;
- financial or payment information;
- messages;
- web browsing history; or
- installed-app inventory.

Firebase or Google may derive coarse location from IP for security/service operation. Re-check Google's latest disclosures to determine whether the current Play form requires a location declaration for the final configuration.

## Security practices

- Data is encrypted in transit.
- Firestore rules limit leaderboard writes and deletion to the authenticated owner and validated board or daily-score documents.
- Progress updates are monotonic and may rise by at most 50 levels per write (new entries start at 50 or below); daily scores can only improve by time, then moves, and must be at least 2 seconds.
- Coins are an append-only ledger: each event is created once and never edited; earn events are capped at 50 coins and spend events at 500.
- Daily scores, progress, and coin events are still submitted directly by the client and only range-checked by Firestore rules; they are not independently replay-validated, so a modified client could forge in-range results.
- Account deletion requires recent provider verification for email and Google accounts.
- Guest accounts can also be deleted.

Do not claim independent security review, data deletion certification, or Families Policy compliance unless completed separately.

## Release blockers

1. Confirm both GitHub Pages URLs remain publicly accessible.
2. Put the public privacy URL in the Play Console store listing and Data Safety form.
3. Put the public account-deletion URL in the Play Console account-deletion field.
4. Deploy the updated `firestore.rules` that allow owner deletion.
5. Confirm the final AAB's Firebase modules (Analytics and Crashlytics enabled), set the Analytics data-retention period in Firebase Console, and update the retention line in the privacy policy.
6. Republish `privacy.html` / the legal site from the updated `PRIVACY_POLICY.md` before the 1.5 release goes live.
7. Complete the Data Safety form using the final Play Console wording.
8. Keep screenshots or exported answers as release evidence.

## Deploy the updated Firestore policy

From the Paint Maze project root, authenticate the Firebase CLI and select the same Firebase project used by `google-services.json`:

```sh
firebase login
firebase use --add
firebase deploy --only firestore:rules,firestore:indexes
```

After deployment, confirm in Firebase Console that the active rule contains:

```text
allow delete: if owns(userId) && playableBoard(boardId);
```

Run the local rules suite before deployment with:

```sh
cd firestore-tests
npm install
JAVA_HOME="/opt/homebrew/opt/openjdk@21/libexec/openjdk.jdk/Contents/Home" \
  PATH="/opt/homebrew/opt/openjdk@21/bin:$PATH" npm test
```
