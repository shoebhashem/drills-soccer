# Drills Soccer

A tactics board and drill app for coaches. The app opens on a 2D formation board: pick a team size (11, 9, 7
or 5-a-side) and a formation, drag any player (yours or the opponent's), double tap a number or name to change it
in place, pinch to zoom, and drag a sub from the bench onto a player to swap them. The board is saved on the phone.

Next: a 2D drill editor (players, cones, mannequins, passes and runs) with 3D playback, then sign-in and
official drills shared with every user.

Unity 6.3 LTS (`6000.3.28f1`), C#, one codebase for Android and iOS.

## What is in the project

| Folder | What it holds |
| --- | --- |
| `Assets/DrillsSoccer/Core/Boards` | The formation board: team sizes, pitch sizes, formations (`Formations`) and every board rule (`Board`: moving, subs, names, undo, saving). No Unity dependency. |
| `Assets/DrillsSoccer/Core` | The drill format (data model), JSON reading/writing with versioning, and the timeline that computes where everything is at any moment. No Unity dependency. |
| `Assets/DrillsSoccer/Runtime` | `DrillPlayer` (pitch, equipment, human-like `PlayerFigure`s, ball and movement lines), `DrillCameraRig` (3D / top view), `Materials` (the only place materials are made, see the pink note below), `AppBootstrap` (entry point). The drill player is kept for drill playback in the next release. |
| `Assets/DrillsSoccer/Runtime/Board` | The board screen (`BoardView`, plus its touch handlers) and the pitch drawing (`PitchTexture`). |
| `Assets/DrillsSoccer/Runtime/Views` | The screens, built in code with uGUI: `AppUI` (canvas, tab bar, saving the board) and `UiKit` helpers. |
| `Assets/DrillsSoccer/Editor` | `BuildScript`: all player/build settings in code (package name `com.drillsoccer.app`), used by CI. |
| `Assets/DrillsSoccer/Tests` | EditMode tests (board rules, drill format and timing) and PlayMode tests (board screen, sample drill plays through). `Tests/Data` holds the sample drill used only by tests. |
| `.github/workflows` | CI: tests on every pull request; signed Android build to Firebase App Distribution on merge to `main`. |

The `Main` scene is created by code (menu **Drills Soccer → Open Main Scene**, and automatically during CI builds).
It only contains the `AppBootstrap` component; everything else is built at runtime.

## Drill format (version 1)

Drills are stored as instructions, never as a rendered animation. Coordinates are metres, origin at the pitch centre,
`x` across the width, `y` along the length.

```json
{
  "formatVersion": 1,
  "id": "official-passing-triangle",
  "title": "Passing triangle and finish",
  "setup": {
    "pitch": { "width": 30, "length": 20 },
    "objects": [ { "id": "cone-a", "type": "cone", "position": { "x": -6, "y": -6 } } ],
    "players": [ { "id": "A", "team": "home", "role": "player", "label": "A", "start": { "x": -6, "y": -6 } } ],
    "ball": { "ownerId": "A" }
  },
  "steps": [
    { "note": "A passes to B",
      "actions": [ { "type": "pass", "playerId": "A", "toPlayerId": "B",
                     "touch":   { "foot": "right", "footPart": "inside" },
                     "receive": { "foot": "left",  "footPart": "inside" } } ] }
  ]
}
```

- **Steps** play one after another. Actions inside a step start together (optionally after `delaySeconds`).
  A step ends when all its actions are done.
- **Action types:** `pass`, `run`, `dribble`, `shot`. Durations come from distance and a default speed, or from `durationSeconds`.
  A pass to a running player arrives when the runner arrives.
- **Feet:** `left`, `right`. **Foot parts:** `inside`, `outside`, `laces`, `sole`, `heel`, `toe`, `thigh`, `chest`, `head`.
- **Teams:** `home`, `away`, `neutral`. **Objects:** `cone`, `goal`, `miniGoal`, `mannequin`, `pole`.
- **Optional library info:** `category`, `equipment`, `area`, `durationMinutes`, `coachingPoints` (list of strings).
- **Versioning:** `formatVersion` is required. Older versions are migrated on load (`DrillSerializer.Migrate`);
  newer versions are rejected with an "update the app" message. Unknown extra fields are ignored, so adding optional
  fields does not need a version bump. Renaming or removing fields does.

## CI (GitHub Actions + GameCI, free tier)

- **Every pull request:** `Tests` runs all EditMode and PlayMode tests. Results show as a check on the PR.
- **Every merge to `main`:** `Android build` runs the tests again, builds a signed APK (IL2CPP, ARM64), keeps it as a
  download on the run page for 14 days, and uploads it to Firebase App Distribution for the `testers` group.
  To use other groups, add a repository variable `FIREBASE_TESTER_GROUPS` (comma separated group aliases).
- **Every merge to `main` (Google Play):** a second job builds a signed app bundle (`.aab`) and keeps it as a download.
  When the repository variable `PLAY_UPLOAD` is `true`, it also uploads it to the Play **Internal testing** track
  (never production). See "Google Play internal testing" below.
- **iOS:** manual only (`iOS build (manual)` workflow), currently a placeholder, to save macOS minutes.

Repository secrets used: `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`, `ANDROID_KEYSTORE_BASE64`,
`ANDROID_KEYSTORE_PASS`, `ANDROID_KEYALIAS_NAME`, `ANDROID_KEYALIAS_PASS`, `FIREBASE_APP_ID`, `FIREBASE_SERVICE_ACCOUNT`, and optionally `PLAY_SERVICE_ACCOUNT`.

### Google Play internal testing (one-time setup, all doable from a phone browser)

1. Play Console: create the app with package name `com.drillsoccer.app` (free, uses the existing developer account).
2. Google Cloud console, Firebase project: enable the **Google Play Android Developer API**.
3. Play Console > Users and permissions: invite the CI service account's email (the `client_email` in the
   `FIREBASE_SERVICE_ACCOUNT` key) with release permissions for this app. To use a separate key instead,
   add it as the secret `PLAY_SERVICE_ACCOUNT`.
4. Download the `.aab` from a `DrillsSoccer-play-N` run artifact, upload it once by hand to
   Testing > Internal testing (Play needs the first upload by hand), and add testers' Gmail addresses.
   Keep Play App Signing on; the CI keystore becomes the upload key.
5. Set the repository variable `PLAY_UPLOAD` to `true`. Every later merge to `main` then lands in Internal testing.
   If Play rejects the upload because the app is still a draft, also set `PLAY_RELEASE_STATUS` to `draft`.

## Working locally

1. Install Unity Hub and Unity `6000.3.28f1` with the Android Build Support module.
2. Open this folder in Unity Hub. First import takes a few minutes.
3. **Drills Soccer → Open Main Scene**, then press Play.
4. Tests: **Window → General → Test Runner**, run EditMode and PlayMode.

## Why the app was pink, and what stops it coming back

A Unity build leaves out every shader that no asset references. The app creates its materials in code, so the
shader was left out and Unity drew everything in its "missing shader" pink. Now every material comes from
`Materials`, which uses only the shaders in `Materials.RequiredShaders`, and `BuildScript.EnsureShadersIncluded`
adds those to *Always Included Shaders* before each build. Two tests guard this: one checks the build setting,
the other checks every renderer of the sample drill uses one of those shaders.
