# Paint Maze Privacy Policy

**Effective date:** December 28, 2026 (draft for version 1.5; update to the publish date)
**Publisher:** `hitrocker`  
**Privacy contact:** `hitrocker27@gmail.com`

**Published policy:** https://hitrocker.github.io/paintmaze/privacy.html

## Overview

Paint Maze is a mobile puzzle game. The game can be played immediately with an automatically created guest account. Players may optionally connect or sign in with Google or email/password to restore progress across installations and participate under a chosen display name.

## Data we process

### Account and identity data

- Firebase user ID.
- Authentication provider (anonymous, Google, or email/password).
- Email address when an email/password account is created, and account information supplied by Google when Google sign-in is used.
- Optional public display name (3–16 supported characters).

Passwords are handled by Firebase Authentication. Paint Maze does not store readable passwords.

### Game and leaderboard data

- Highest completed level for each difficulty.
- Best daily-puzzle completion time and move count for each UTC day played.
- Public display name.
- Timestamps for when leaderboard progress was reached or updated.

Leaderboard display names and progress are visible to authenticated Paint Maze players. Email addresses are not placed in leaderboard records.

### Coins and cosmetics data

- A history of coin changes (amount, reason such as "level cleared" or "hint bought", and server time), from which the coin balance is calculated.
- Owned and equipped ball skins and daily free-hint usage.

This data is private to the account and is not shown to other players.

### Device-local data

The app stores the selected difficulty, per-account progress and coin cache, theme, sound, haptics, paint-splash and daily-reminder preferences, and the number of days the game was opened (used only to decide when to ask for a review) on the device. Generated-level cache files may also be stored locally. This data normally remains until it is reset, deleted through the applicable account flow, or the app is uninstalled.

### Analytics data

Paint Maze uses Google Analytics for Firebase to understand how the game is played and where players get stuck. It records gameplay events such as starting, finishing, restarting, or leaving a level (with difficulty, level number, move count, and time taken), hint use, and coins earned or spent, together with the app-instance identifier, device model, operating-system and app version, language, and approximate country derived from the IP address. Analytics data is not used for advertising, and advertising-ID collection is turned off.

### Crash and diagnostics data

Paint Maze uses Firebase Crashlytics to receive crash reports and serious error reports. A report may include the stack trace, device model, operating-system and app version, free memory and disk space, orientation, the time of the crash, and the Crashlytics installation identifier.

### Notifications

If the player allows notifications, the app schedules one local reminder per day for the daily puzzle. Reminders are scheduled on the device; no push token is created or sent to us. Reminders can be turned off in **Settings** or in the device's notification settings.

### Ratings and reviews

After several days of play the app may ask Google Play to show its in-app review card. The review flow is run entirely by Google Play; Paint Maze does not receive the rating, the review text, or whether a review was left.

## Why we process data

We process data to:

- create and authenticate guest or registered accounts;
- restore and merge game progress;
- operate global progress and daily-puzzle leaderboards;
- keep the app secure, reliable, and functional, including diagnosing crashes;
- understand gameplay (for example, which levels are too hard) to improve the game;
- remind players about the daily puzzle when they have allowed notifications;
- remember device preferences; and
- comply with legal obligations.

## Legal bases

Where applicable, processing is necessary to provide the game and account features requested by the player, for legitimate interests in operating and securing the service, or based on consent where a platform or law requires it.

## Service providers

Paint Maze uses Google Firebase, including Firebase Authentication, Cloud Firestore, Google Analytics for Firebase, and Firebase Crashlytics. Google may process data on the publisher's behalf under its Firebase terms and privacy documentation:

- https://firebase.google.com/support/privacy
- https://policies.google.com/privacy

Google sign-in also uses Android Credential Manager and Google identity services.

## Sharing and sale

We do not sell personal data. Data is shared with service providers only as needed to operate the features described above, or when required by law. A player's chosen display name and leaderboard progress are intentionally shared with other authenticated players.

## Retention

- Firebase Authentication account data is retained while the account exists.
- Leaderboard records and coin history are retained while the account exists unless removed earlier.
- Google Analytics for Firebase event data is kept for the retention period set in the Firebase project (configure 2 or 14 months before release and state the chosen value here).
- Crashlytics crash reports are kept for 90 days.
- Account deletion removes the current user's progress, daily-puzzle leaderboard records, coin history, and cosmetics data, and then deletes the Firebase Authentication account. Analytics and crash data are not linked to the account's user ID and expire on the schedules above.
- Device-local preferences remain after account deletion because they are device settings rather than account data. The deleted user's local progress is removed.
- Service providers may retain limited logs or backups under their own documented retention schedules and legal obligations.

## Account and data deletion

In the app, open **Account → Delete Account**, review both confirmation steps, and complete provider reauthentication when requested. The app deletes the signed-in user's leaderboard records, coin history and cosmetics data, Firebase Authentication account, and that user's local progress, then starts a fresh guest session.

An external deletion-request page is provided at:

https://hitrocker.github.io/paintmaze/account-deletion.html

If the app cannot be accessed, contact `hitrocker27@gmail.com`. Verification may be required to prevent unauthorized deletion.

## Security

We use Firebase authentication, owner-scoped Firestore security rules, encrypted HTTPS transport provided by Firebase, and provider reauthentication for sensitive deletion actions. No system can guarantee absolute security.

## Children's privacy

Paint Maze is not directed to children under 13 (or the minimum age required in the user's country) and does not knowingly seek personal data from such children. If you believe a child provided personal data contrary to applicable law, contact us for review and deletion.

## Data not intentionally collected

Paint Maze does not intentionally request precise location, contacts, photos, videos, audio recordings, health information, payment-card details, SMS, or call logs.

## International processing

Firebase and Google may process information in countries other than the player's country. Applicable contractual and legal safeguards are described in Google's privacy and data-processing documentation.

## Your choices and rights

Players may use a guest account, choose whether to connect Google or email, change their public display name, sign out, or delete their account. Depending on location, users may also have rights to access, correct, object to, restrict, or request deletion of personal data. Contact the privacy address above.

## Changes

This policy may be updated when app features, providers, or laws change. The effective date will be updated and material changes will be communicated as required.

## Contact

`hitrocker`  
`hitrocker27@gmail.com`
