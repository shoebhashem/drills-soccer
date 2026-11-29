# Drills Soccer

A soccer drill library for coaches. Official drills are visible to everyone, and coaches can build their own
drills by placing players and choosing passes, receives and runs (including the foot and the part of the foot).
The app animates each drill.

Unity 6.3 LTS (`6000.3.28f1`), C#, one codebase for Android and iOS.

## What is in the project

| Folder | What it holds |
| --- | --- |
| `Assets/DrillsSoccer/Core` | The drill format (data model), JSON reading/writing with versioning, and the timeline that computes where everything is at any moment. No Unity dependency. |
| `Assets/DrillsSoccer/Runtime` | `DrillPlayer` (draws simple shapes and plays a drill) and `AppBootstrap` (app entry point with play/pause). |
| `Assets/DrillsSoccer/Editor` | `BuildScript`: all player/build settings in code (package name `com.drillsoccer.app`), used by CI. |
| `Assets/DrillsSoccer/Tests` | EditMode tests (format and timing) and PlayMode tests (the sample drill plays through). |
| `Assets/Resources/Drills` | Sample drill JSON. |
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
- **Versioning:** `formatVersion` is required. Older versions are migrated on load (`DrillSerializer.Migrate`);
  newer versions are rejected with an "update the app" message. Unknown extra fields are ignored, so adding optional
  fields does not need a version bump. Renaming or removing fields does.

## CI (GitHub Actions + GameCI, free tier)

- **Every pull request:** `Tests` runs all EditMode and PlayMode tests. Results show as a check on the PR.
- **Every merge to `main`:** `Android build` runs the tests again, builds a signed APK (IL2CPP, ARM64), keeps it as a
  download on the run page for 14 days, and uploads it to Firebase App Distribution for the `testers` group.
  To use other groups, add a repository variable `FIREBASE_TESTER_GROUPS` (comma separated group aliases).
- **iOS:** manual only (`iOS build (manual)` workflow), currently a placeholder, to save macOS minutes.

Repository secrets used: `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`, `ANDROID_KEYSTORE_BASE64`,
`ANDROID_KEYSTORE_PASS`, `ANDROID_KEYALIAS_NAME`, `ANDROID_KEYALIAS_PASS`, `FIREBASE_APP_ID`, `FIREBASE_SERVICE_ACCOUNT`.

## Working locally

1. Install Unity Hub and Unity `6000.3.28f1` with the Android Build Support module.
2. Open this folder in Unity Hub. First import takes a few minutes.
3. **Drills Soccer → Open Main Scene**, then press Play.
4. Tests: **Window → General → Test Runner**, run EditMode and PlayMode.
