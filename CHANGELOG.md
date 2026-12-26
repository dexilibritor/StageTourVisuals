# Changelog

## 0.10.6
- New: note hits set off a quick, low burst of fire in the lane's color (`HitStyle = Flame`), with `HitFlameSpeed` and `HitFlamePunch` to adjust it.
- Fixed: small black flecks around a button while a sustain was held and just after it was let go. They came from the game's own ring and glow, which the mod's effects now replace.
- New defaults: `HitStyle = Flame`, `FretStyle = Glass` and `SustainFlame = Lively`. If you are updating, your settings file keeps your old choices; change them there or delete the file to get the new look.

## 0.9.10
- Fixed: tiny speckles around the frets, where the stage showed through single-pixel gaps in the game's fret openings.

## 0.9.9
- New setting `SustainFlameSpeed` (0.5 to 3) for how fast the sustain flame moves.
- The flame is faster by default: 2.5 instead of 1. Set `SustainFlameSpeed = 1` for the speed in 0.9.8.

## 0.9.8
- Fixed: a sustain you let go early left a dim trail sliding past the frets. It now fades out at the fret in a quarter of a second.

## 0.9.7
- A small symmetric flame burns in the button while a sustain is held (`SustainFlame`).
- The sustain beam lines up better in the outer lanes.

## 0.9.6
- A held sustain's beam runs through the raised button (`SustainThroughFret`).
- Sustains no longer vanish just before their end (`SteadySustains`). Scoring and timing are unchanged.

## 0.9.5
- Glass frets show the board through their centers.
- Missed notes no longer pick up patches of lane color.

## 0.9.4
- New fret style, `Glass`: a bright rim around see-through tinted glass.

## 0.9.3
- The hit pulse runs from the middle of the button to its rim, so it never reaches the next fret.

## 0.9.2
- Fret and hit glow stay inside their own lane.

## 0.9.1
- Slightly softer notes and sustains (`NoteSoftness`).

## 0.9.0
- New default fret style, `Rim`: a bright colored rim around a darker glass center. The previous look is kept as `FretStyle = Arcade`.

## 0.8.1
- Toned-down frets: one softer highlight, satin gunmetal rings with light wear, less glow at rest.

## 0.8.0
- 3D-rendered frets that pop up on hits and sustains, replacing the game's own buttons.

## 0.7.1
- More natural frets: one shared light source, fine surface texture and brushed metal.

## 0.7.0
- Glossy molded frets with thin lit borders and dark metal frames.

## 0.6.0
- Solid, richer note colors without the dark patch (`SolidNotes`).
- Fret glow evened out across the five lanes.

## 0.5.0
- Frets redrawn sharp at 4K, with stronger colors, darker metal frames and clearer glass centers.

## 0.4.0
- Richer fret rims and colored-glass centers with depth (`DeepFrets`).

## 0.3.0
- New default hit effect: an expanding ring and soft glow instead of sparks and debris (`HitStyle`).
- Held sustains pulse gently instead of throwing sparks.
- Missed or dropped sustains no longer leave a gray tail (`HideMissedSustains`).

## 0.2.1
- Fixed see-through boxes around the frets and above a held fret, caused by venue fog showing on the lights.
- Softer beam when a fret is held.

## 0.2.0
- Fixed lights stuck on at full white.
- New lane-colored fret glow that reacts to holding and hitting, softer beams and thinner edge lights.
- Fixed errors from the hidden left-handed frets, and improved red and yellow detection.

## 0.1.0
- First test build.
