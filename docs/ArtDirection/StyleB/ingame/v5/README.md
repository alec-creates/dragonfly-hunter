# Style B in-game screenshots, pass 5

Same capture setup and shot list as v4 (development build of MarshRun at 1600x900, seed 000CY9J, host and client on
one machine; day, dusk and night are day-cycle phases 0.03, 0.25 and 0.5; the predator vignette is hidden for the
capture). The nymph, chase and `player_` shots come from a run with a dragonfly lineage, everything else from a mantis
run. One capture pass, no retune after it.

Pass 5 changes:

- Broad leaves (skunk cabbage, arrowhead, fern fronds) now clear out of a close chase camera's line of sight: WindFoliage
  `_ClearSight` dithers out their pixels inside the camera-to-mantis tube and right in front of the lens (shadows stay).
  The mantis camera's reed corridor is wider at the lens, and blades near it lose their dark base shading.
- Nectar flowers within 4 m of a pond are at most 1 m tall, easing back to the full 0.8 to 2.4 m by 16 m, so they no
  longer stand in front of the water from the bank.
- Day grade: saturation -22 to -38, exposure -0.6 to -0.1. Night grade: exposure -0.3 to +0.2.

## Measured (0 to 1)

Each cell is % pure black (0,0,0) / % near-black (luma under 0.05) / darkest-5% (5th percentile of luma) / mean luma /
mean HSV saturation.

| Shot | v4 | v5 |
| --- | --- | --- |
| `client_dragonfly_chase` | 0.0% / 1.7% / 0.077 / 0.186 / 0.66 | 0.0% / 0.7% / 0.121 / 0.301 / 0.38 |
| `client_dragonfly_closeup` | 0.0% / 1.3% / 0.125 / 0.279 / 0.51 | 0.0% / 1.0% / 0.119 / 0.348 / 0.35 |
| `client_mantis_cam` | 0.0% / 69.2% / 0.011 / 0.101 / 0.86 | 0.0% / 36.3% / 0.019 / 0.177 / 0.65 |
| `client_mantis_closeup` | 0.0% / 3.0% / 0.059 / 0.232 / 0.61 | 0.0% / 74.6% / 0.003 / 0.066 / 0.88 |
| `client_nymph_underwater` | 0.0% / 0.0% / 0.073 / 0.169 / 0.44 | 0.0% / 0.0% / 0.073 / 0.169 / 0.44 |
| `day_pond` | 0.0% / 12.7% / 0.033 / 0.179 / 0.72 | 0.0% / 8.0% / 0.044 / 0.242 / 0.48 |
| `day_wide` | 0.0% / 4.4% / 0.058 / 0.230 / 0.60 | 0.0% / 0.4% / 0.113 / 0.320 / 0.37 |
| `dragonfly_closeup` | 0.0% / 0.9% / 0.137 / 0.288 / 0.51 | 0.0% / 0.8% / 0.178 / 0.362 / 0.33 |
| `dusk_pond` | 0.0% / 35.2% / 0.028 / 0.187 / 0.70 | 0.0% / 35.1% / 0.028 / 0.191 / 0.70 |
| `dusk_wide` | 0.0% / 4.5% / 0.052 / 0.243 / 0.59 | 0.0% / 4.1% / 0.052 / 0.251 / 0.58 |
| `host_dragonfly_chase` | 0.0% / 1.8% / 0.089 / 0.213 / 0.60 | 0.0% / 1.2% / 0.121 / 0.297 / 0.38 |
| `host_nymph_underwater` | 0.0% / 0.0% / 0.074 / 0.170 / 0.44 | 0.0% / 0.0% / 0.074 / 0.170 / 0.44 |
| `host_nymph_underwater_night` | 0.0% / 26.0% / 0.042 / 0.131 / 0.55 | 0.0% / 26.1% / 0.042 / 0.131 / 0.55 |
| `mantis_cam_camouflaged` | 0.0% / 19.2% / 0.020 / 0.181 / 0.69 | 0.0% / 46.8% / 0.016 / 0.149 / 0.70 |
| `mantis_cam_molt` | 0.0% / 19.1% / 0.022 / 0.183 / 0.69 | 0.0% / 48.2% / 0.016 / 0.147 / 0.71 |
| `mantis_cam_night` | 0.0% / 39.8% / 0.010 / 0.076 / 0.49 | 0.0% / 53.9% / 0.007 / 0.053 / 0.49 |
| `mantis_closeup` | 0.0% / 22.2% / 0.017 / 0.173 / 0.73 | 0.0% / 2.3% / 0.084 / 0.292 / 0.39 |
| `night_dragonfly_closeup` | 0.0% / 21.8% / 0.028 / 0.091 / 0.53 | 0.0% / 16.6% / 0.034 / 0.071 / 0.54 |
| `night_mantis_closeup` | 0.0% / 67.0% / 0.007 / 0.051 / 0.52 | 0.0% / 4.6% / 0.055 / 0.087 / 0.47 |
| `night_pond` | 0.0% / 60.0% / 0.010 / 0.063 / 0.49 | 0.0% / 22.1% / 0.014 / 0.089 / 0.47 |
| `night_wide` | 0.0% / 40.5% / 0.020 / 0.077 / 0.50 | 0.0% / 10.6% / 0.032 / 0.095 / 0.48 |
| `player_dragonfly_closeup` | 0.0% / 1.0% / 0.120 / 0.276 / 0.50 | 0.0% / 0.6% / 0.165 / 0.359 / 0.33 |

Notes: `client_mantis_closeup` is framed by the capture tool's own camera, which no longer gets the reed parting (the
tool still sets the retired `_DH_NearClear`), so a reed wall covers it; it is a capture-tool issue, not gameplay.
`client_nymph_underwater` and `host_nymph_underwater*` use the underwater grade, which pass 5 did not touch.

Against the pass 5 targets: the leaf no longer hides the mantis in `client_mantis_cam` and the flower is out of the pond
in `day_wide`; `day_pond` (0.24, sat 0.48) and `night_pond` (0.089) landed; `day_wide` overshot to 0.32 (the flower that
filled its foreground is gone, so the frame brightened more than the grade alone) and day saturation dropped below the
0.50 to 0.58 band in the brighter shots (0.37 to 0.39) while the reed-heavy mantis cameras stayed at 0.70. The mantis
cameras still read 36 to 54% near-black: the reed stems themselves are near-black, not only the base shading.
