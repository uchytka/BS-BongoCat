# NoteCutKeypress

Minimal Beat Saber **1.40.8** mod (BSIPA + SiraUtil).

On every **successful note cut** (not a miss, not a bomb, not a bad cut), it simulates one keyboard key press so external apps like **Bongo Cat** can react.

## Features

- Good cut only → one key tap
- Configurable keys (default: **F13** left / **F14** right — unused by Windows)
- Optional same key for both hands
- No UI

## Requirements

- Beat Saber **1.40.8**
- **BSIPA**
- **SiraUtil** (install via Mod Assistant / BSManager / BeatMods)

## Install (pre-built)

1. Build the project (see below) or copy `NoteCutKeypress.dll` into:
   ```
   <Beat Saber>\Plugins\
   ```
2. Launch Beat Saber once so BSIPA creates the config.
3. Edit keys if you want:
   ```
   <Beat Saber>\UserData\NoteCutKeypress.json
   ```

### Config example

```json
{
  "Enabled": true,
  "LeftHandKey": "F13",
  "RightHandKey": "F14",
  "IncludeBurstSliderHeads": true
}
```

Same key for both hands (example):

```json
{
  "Enabled": true,
  "LeftHandKey": "F13",
  "RightHandKey": "F13",
  "IncludeBurstSliderHeads": true
}
```

Supported key values: `Space`, `A`–`Z`, `0`–`9`, `Enter`, `F1`–`F24`, arrow names, or hex like `0x7C`.

## Build

1. Open `NoteCutKeypress.csproj` and set `BeatSaberDir` to your 1.40.8 install, e.g.:
   ```xml
   <BeatSaberDir>C:\Path\To\Beat Saber 1.40.8</BeatSaberDir>
   ```
2. Make sure **SiraUtil** is already in that install’s `Plugins` folder.
3. Build:
   ```bat
   dotnet build -c Release
   ```
4. The DLL is copied automatically to `Plugins` after a successful build.

## How it works

1. SiraUtil installs `NoteCutKeyListener` into the local player Zenject context.
2. It subscribes to `ScoreController.scoringForNoteStartedEvent`.
3. If the element is a `GoodCutScoringElement` for a normal note (or chain head), it calls Win32 `SendInput` to tap the configured virtual key.

## Notes

- Works best when Beat Saber is the focused window (normal for VR / FPFC).
- Misses, bad cuts, and bombs do **not** send keys.
- Chain *beads* (slider elements) are ignored; only the head is optional.
