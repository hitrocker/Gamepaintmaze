#!/usr/bin/env python3
import argparse
import json
import urllib.error
import urllib.parse
import urllib.request
from datetime import datetime, timezone
from pathlib import Path


PROJECT_ID = "hitrocker-paintmaze"
API_KEY = "AIzaSyATFj18hqTqHkLll6ikLDHlTE-g39LSTto"
ROOT = Path(__file__).resolve().parents[1]
STATE_PATH = (
    ROOT / "Library" / "PaintMazeDailyLeaderboardSeed" / "seed-users.json"
)

SCORES = [
    ("QuickFox", 3975, 31),
    ("MazeMaven", 4210, 29),
    ("PaintRush", 4560, 27),
    ("TileAce", 4890, 25),
    ("SwiftRoll", 5240, 24),
    ("NeonPath", 5680, 23),
    ("GlidePro", 6110, 22),
    ("ColorZip", 6740, 21),
    ("DashDot", 7390, 20),
    ("RollStar", 8120, 19),
    ("PuzzlePop", 9340, 18),
    ("InkSprint", 10850, 17),
]


def request_json(url, payload=None, token=None, method="POST", form=False):
    headers = {}
    data = None
    if payload is not None:
        if form:
            data = urllib.parse.urlencode(payload).encode("utf-8")
            headers["Content-Type"] = "application/x-www-form-urlencoded"
        else:
            data = json.dumps(payload).encode("utf-8")
            headers["Content-Type"] = "application/json"
    if token:
        headers["Authorization"] = f"Bearer {token}"

    request = urllib.request.Request(
        url,
        data=data,
        headers=headers,
        method=method,
    )
    try:
        with urllib.request.urlopen(request, timeout=30) as response:
            body = response.read()
            return json.loads(body) if body else {}
    except urllib.error.HTTPError as error:
        body = error.read().decode("utf-8", errors="replace")
        raise RuntimeError(
            f"{method} {url} failed: {error.code} {body}"
        ) from error


def sign_up_anonymous():
    return request_json(
        f"https://identitytoolkit.googleapis.com/v1/accounts:signUp?key={API_KEY}",
        {"returnSecureToken": True},
    )


def refresh_id_token(refresh_token):
    result = request_json(
        f"https://securetoken.googleapis.com/v1/token?key={API_KEY}",
        {
            "grant_type": "refresh_token",
            "refresh_token": refresh_token,
        },
        form=True,
    )
    return result["id_token"], result["refresh_token"]


def document_name(day_id, uid):
    return (
        f"projects/{PROJECT_ID}/databases/(default)/documents/"
        f"dailyScores/{day_id}_{uid}"
    )


def write_score(token, uid, day_id, name, elapsed_ms, moves):
    request_json(
        f"https://firestore.googleapis.com/v1/projects/{PROJECT_ID}"
        "/databases/(default)/documents:commit",
        {
            "writes": [
                {
                    "update": {
                        "name": document_name(day_id, uid),
                        "fields": {
                            "dayId": {"stringValue": day_id},
                            "userId": {"stringValue": uid},
                            "displayName": {"stringValue": name},
                            "elapsedMs": {
                                "integerValue": str(elapsed_ms)
                            },
                            "moveCount": {"integerValue": str(moves)},
                        },
                    },
                    "updateTransforms": [
                        {
                            "fieldPath": "submittedAt",
                            "setToServerValue": "REQUEST_TIME",
                        },
                        {
                            "fieldPath": "updatedAt",
                            "setToServerValue": "REQUEST_TIME",
                        },
                    ],
                }
            ]
        },
        token=token,
    )


def delete_score(token, uid, day_id):
    try:
        request_json(
            "https://firestore.googleapis.com/v1/"
            + document_name(day_id, uid),
            token=token,
            method="DELETE",
        )
    except RuntimeError as error:
        if " 404 " not in str(error):
            raise


def delete_account(token):
    request_json(
        f"https://identitytoolkit.googleapis.com/v1/accounts:delete?key={API_KEY}",
        {"idToken": token},
    )


def save_state(state):
    STATE_PATH.parent.mkdir(parents=True, exist_ok=True)
    STATE_PATH.write_text(json.dumps(state, indent=2), encoding="utf-8")


def load_state():
    if not STATE_PATH.exists():
        return {"projectId": PROJECT_ID, "dayId": None, "users": []}
    return json.loads(STATE_PATH.read_text(encoding="utf-8"))


def seed():
    state = load_state()
    if state["users"]:
        raise RuntimeError(
            f"Seed data already exists at {STATE_PATH}. "
            "Run with --cleanup before seeding again."
        )

    day_id = datetime.now(timezone.utc).strftime("%Y%m%d")
    state["dayId"] = day_id
    for index, (name, elapsed_ms, moves) in enumerate(SCORES, start=1):
        auth = sign_up_anonymous()
        user = {
            "uid": auth["localId"],
            "name": name,
            "refreshToken": auth["refreshToken"],
        }
        state["users"].append(user)
        save_state(state)
        write_score(
            auth["idToken"],
            user["uid"],
            day_id,
            name,
            elapsed_ms,
            moves,
        )
        print(
            f"[{index:02d}/{len(SCORES)}] "
            f"{name}: {elapsed_ms / 1000:.3f}s, {moves} moves"
        )

    print(f"Seeded {len(SCORES)} temporary scores for UTC day {day_id}.")


def cleanup():
    state = load_state()
    users = state.get("users", [])
    day_id = state.get("dayId")
    if not users:
        print("No temporary daily scores found.")
        return

    remaining = users.copy()
    for index, user in enumerate(users, start=1):
        token, new_refresh_token = refresh_id_token(user["refreshToken"])
        user["refreshToken"] = new_refresh_token
        save_state(state)
        delete_score(token, user["uid"], day_id)
        delete_account(token)
        remaining.remove(user)
        state["users"] = remaining
        save_state(state)
        print(f"[{index:02d}/{len(users)}] Removed {user['name']}")

    STATE_PATH.unlink(missing_ok=True)
    print("Removed all temporary daily scores and accounts.")


def status():
    state = load_state()
    print(f"UTC day: {state.get('dayId') or 'none'}")
    print(f"Tracked temporary users: {len(state.get('users', []))}")
    print(f"State file: {STATE_PATH}")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--cleanup", action="store_true")
    parser.add_argument("--status", action="store_true")
    args = parser.parse_args()

    if args.cleanup:
        cleanup()
    elif args.status:
        status()
    else:
        seed()


if __name__ == "__main__":
    main()
