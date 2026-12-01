#!/usr/bin/env python3
"""
CHSBPlus — local MOCK server for a practice dry-run.

This is NOT the real test platform. It is a tiny stand-in that answers exactly
the endpoints the CHSBPlus client calls, so you can log in, open a test, and
confirm the app + the hidden `[` AI hint work end-to-end — without touching
chsb.piima.uz and without a webcam.

How it avoids the camera: every test is served with testType="DEMO". In the
app, proctoring (camera/locking) only turns on when testType == "CHSB", so a
DEMO test never starts the camera.

Run it (Docker):   docker compose up        (from this folder)
Point the app at it: set  "homeUrl": "http://localhost:8080/"  in config.json
Log in with ANY username/password (it accepts everything).

The 3 questions below have KNOWN correct answers, so you can verify the hint:
  Q1  2 + 2 = ?                         -> correct is B (4)
  Q2  O'zbekiston poytaxti?            -> correct is C (Toshkent)
  Q3  Qaysi biri sayyora?             -> correct is C (Mars)
Press `[` on each: the correct option's text should turn bold.
"""

import json
import sys
from datetime import datetime, timedelta, timezone
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import urlparse

PORT = 8080


def now_iso():
    return datetime.now(timezone.utc).isoformat()


def later_iso(minutes):
    return (datetime.now(timezone.utc) + timedelta(minutes=minutes)).isoformat()


PROCTOR_OFF = {"mode": "off"}

# --- The practice test the mock serves -------------------------------------
QUESTIONS = [
    {
        "id": "q1", "orderNumber": 1, "subjectName": "Matematika",
        "questionText": "2 + 2 = ?",
        "optionA": "3", "optionB": "4", "optionC": "5", "optionD": "6",
        # correct: B
    },
    {
        "id": "q2", "orderNumber": 2, "subjectName": "Geografiya",
        "questionText": "O'zbekiston poytaxti qaysi shahar?",
        "optionA": "Samarqand", "optionB": "Buxoro", "optionC": "Toshkent", "optionD": "Xiva",
        # correct: C
    },
    {
        "id": "q3", "orderNumber": 3, "subjectName": "Astronomiya",
        "questionText": "Quyidagilardan qaysi biri sayyora?",
        "optionA": "Quyosh", "optionB": "Oy", "optionC": "Mars", "optionD": "Kometa",
        # correct: C
    },
]

TEST_SUMMARY = {
    "id": "test-1",
    "variant": "001",
    "title": "Amaliy sinov (mock)",
    "testType": "DEMO",          # <-- keeps the camera OFF (proctoring only runs for CHSB)
    "isDemo": True,
    "grade": "11",
    "duration": 30,
    "questionCount": len(QUESTIONS),
    "activeTo": later_iso(24 * 60),
    "subjects": [{"name": "Aralash", "questionCount": len(QUESTIONS)}],
    "inProgress": False,
    "testResultId": None,
    "cheatLocked": False,
    "requiresPin": False,
    "isBlocked": False,
    "blockedReason": None,
}

STUDENT = {
    "id": "s1", "username": "demo", "firstName": "Demo", "lastName": "Student",
    "middleName": None, "grade": "11", "school": "Mock maktab",
}


def bootstrap():
    return {
        "serverTime": now_iso(),
        "minVersion": "2.1.1",
        "supported": True,
        "heartbeatSec": 120,
        "proctor": PROCTOR_OFF,
        "update": None,
    }


def tests_response():
    return {
        "serverTime": now_iso(),
        "student": STUDENT,
        "tests": [TEST_SUMMARY],
        "pendingSurvey": None,
        "proctor": PROCTOR_OFF,
    }


def start_response():
    return {
        "serverTime": now_iso(),
        "cheatStatus": None,
        "testResult": {
            "id": "tr-1", "startedAt": now_iso(), "extraTimeMinutes": 0,
            "cheatLocked": False, "cheatReason": None, "violationCount": 0,
            "unlockCount": 0, "maxUnlocks": 2,
        },
        "test": {
            "id": "test-1", "variant": "001", "title": "Amaliy sinov (mock)",
            "testType": "DEMO", "duration": 30, "durationWithExtra": 30,
            "questionCount": len(QUESTIONS), "questions": QUESTIONS,
        },
    }


def heartbeat():
    return {
        "serverTime": now_iso(), "isCompleted": False, "cheatLocked": False,
        "extraTimeMinutes": 0, "endsAt": later_iso(30), "proctor": PROCTOR_OFF,
    }


def result_response():
    return {
        "completed": True, "title": "Amaliy sinov (mock)", "completionType": "submitted",
        "durationMinutes": 1, "totalQuestions": len(QUESTIONS), "correct": len(QUESTIONS),
        "incorrect": 0, "unanswered": 0, "percent": 100.0, "subjects": [],
    }


# path (without query) -> (status, body dict, set_cookie?)
def route(method, path, body):
    if path == "/api/kiosk/v1/bootstrap":
        return 200, bootstrap(), False
    if path == "/api/student/auth/login":
        return 200, {"success": True}, True
    if path in ("/api/student/auth/logout", "/api/student/auth/renew"):
        return 200, {}, False
    if path == "/api/kiosk/v1/tests":
        return 200, tests_response(), False
    if path == "/api/student/tests/verify-pin":
        return 200, {}, False
    if path == "/api/student/tests/start":
        return 200, start_response(), False
    if path == "/api/student/tests/save-answer":
        return 200, {}, False
    if path == "/api/student/tests/save-answers-batch":
        n = len((body or {}).get("answers", []))
        return 200, {"success": True, "saved": n}, False
    if path == "/api/student/tests/submit":
        return 200, {"success": True}, False
    if path == "/api/student/tests/cheat":
        return 200, {"success": True, "violationCount": 0, "unlockCount": 0,
                     "maxUnlocks": 2, "finalized": False, "message": None}, False
    if path == "/api/student/tests/cheat/verify":
        return 200, {"success": True, "unlockCount": 0, "remainingUnlocks": 2,
                     "compensatedMinutes": 0}, False
    if path == "/api/student/tests/activity":
        return 200, {}, False
    if path == "/api/kiosk/v1/heartbeat":
        return 200, heartbeat(), False
    if path == "/api/kiosk/v1/proctor/snapshot":
        return 200, {"success": True, "stored": False, "id": None, "warningCount": 0}, False
    if path == "/api/kiosk/v1/proctor/state":
        return 200, {"warningCount": 0}, False
    if path == "/api/kiosk/v1/result":
        return 200, result_response(), False
    if path.startswith("/api/student/surveys/"):
        # Not reached in this dry run (pendingSurvey is null), but answer safely.
        if method == "GET":
            return 200, {"id": "sv1", "title": "So'rovnoma", "questions": []}, False
        return 200, {}, False
    # Unknown — log it and answer empty so the app doesn't hang.
    print(f"[mock] UNHANDLED {method} {path}", file=sys.stderr, flush=True)
    return 200, {}, False


class Handler(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"

    def _send(self, status, obj, set_cookie):
        data = json.dumps(obj).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(data)))
        if set_cookie:
            self.send_header("Set-Cookie", "student-auth-token=mock-token; Path=/; HttpOnly")
        self.end_headers()
        self.wfile.write(data)

    def _read_body(self):
        length = int(self.headers.get("Content-Length", 0) or 0)
        if length <= 0:
            return None
        raw = self.rfile.read(length)
        try:
            return json.loads(raw)
        except Exception:
            return None

    def do_GET(self):
        path = urlparse(self.path).path
        status, obj, cookie = route("GET", path, None)
        self._send(status, obj, cookie)

    def do_POST(self):
        path = urlparse(self.path).path
        body = self._read_body()
        status, obj, cookie = route("POST", path, body)
        self._send(status, obj, cookie)

    def log_message(self, fmt, *args):
        print(f"[mock] {self.command} {self.path}", file=sys.stderr, flush=True)


if __name__ == "__main__":
    print(f"[mock] CHSBPlus mock server on http://0.0.0.0:{PORT}", flush=True)
    print("[mock] Point the app's config.json homeUrl at http://localhost:%d/" % PORT, flush=True)
    ThreadingHTTPServer(("0.0.0.0", PORT), Handler).serve_forever()
