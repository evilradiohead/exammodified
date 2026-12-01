# CHSBPlus — local mock server (practice dry-run)

A tiny stand-in for the real test platform so you can confirm the **practice app
+ the hidden `[` AI hint** work end-to-end on your laptop — **without** touching
`chsb.piima.uz` and **without a webcam**.

It is not the real platform. It only answers the handful of endpoints the
CHSBPlus client calls, always lets you log in, and serves one 3-question test.

## Why no camera

Proctoring (camera + locking) only turns on when a test's `testType == "CHSB"`.
This mock serves the test as `testType: "DEMO"`, so the camera never starts.

## 1. Start the mock (Docker)

From **this `mock-server` folder**, in a terminal on the Windows laptop:

```bash
docker compose up --build
```

Leave it running. You should see `CHSBPlus mock server on http://0.0.0.0:8080`.

(No-build alternative, same result:)

```bash
docker run --rm -p 8080:8080 -v "%cd%:/app" -w /app python:3.12-slim python mock_server.py
```

Quick check it's up — open `http://localhost:8080/api/kiosk/v1/bootstrap` in a
browser; you should see JSON with `"supported": true`.

## 2. Point the practice app at it

Put the included **`config.json`** next to `CHSBPlus.exe` (the practice build),
replacing the one that shipped in the download. The important lines:

```json
{
  "homeUrl": "http://localhost:8080/",
  "allowInsecureHttp": true,
  "cameraPolicy": "never",
  "aiApiKey": "PASTE_YOUR_GEMINI_KEY_HERE",
  "aiModel": "gemini-2.0-flash"
}
```

Paste your free Gemini key into `aiApiKey` (get one at
[aistudio.google.com](https://aistudio.google.com) — no card). The key goes
**only** in this file, never anywhere else.

## 3. Run the dry run

1. Launch the practice `CHSBPlus.exe`.
2. At the login screen, type **any** username and password (the mock accepts all).
3. Open the test **"Amaliy sinov (mock)"** → **Testni boshlash**.
4. On each question press **`[`**. After ~1-2s the correct option turns **bold**:

   | Question | Correct option that should bold |
   |----------|--------------------------------|
   | `2 + 2 = ?` | **B** (4) |
   | `O'zbekiston poytaxti qaysi shahar?` | **C** (Toshkent) |
   | `Quyidagilardan qaysi biri sayyora?` | **C** (Mars) |

If the right option bolds on all three, the whole chain works: app renders
questions, `[` is wired, Gemini is reachable with your key, and the full-screen
layout is correct. You're ready for the real practice test.

## If the hint does NOT appear

- **Nothing bolds, app otherwise fine** → almost always the Gemini key. Check
  `aiApiKey` in the `config.json` that sits next to the exe. Confirm the key
  works on its own with the one-liner in the main project README (`x-goog-api-key`).
- **App can't reach the server** ("Serverga ulanmoqda..." stuck) → the mock
  isn't running, or Docker didn't publish port 8080. Confirm step 1's browser check.
- Look at the app log: `%LOCALAPPDATA%\CHSB Plus\logs\kiosk.log` — a line
  `AI yordam: API kalit sozlanmagan` means the key field is empty/misplaced.
- Watch the `docker compose up` terminal — every request the app makes is printed
  there, so you can see login/tests/start arrive.

## Stop it

`Ctrl+C` in the terminal, or `docker compose down`.
