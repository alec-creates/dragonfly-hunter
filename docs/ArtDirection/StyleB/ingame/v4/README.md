# Style B in-game screenshots, pass 4

Same capture setup and shot list as v3 (development build of MarshRun at 1600x900, seed 000CY9J, host and client on
one machine; day, dusk and night are day-cycle phases 0.03, 0.25 and 0.5; the predator vignette is hidden for the
capture). The nymph, chase and `player_` shots come from a run with a dragonfly lineage, everything else from a mantis run.

Pass 4 as first written (commit 40a89cb) removed every pure-black pixel but overshot: the darks floated at 0.15 to 0.33
and day_wide brightened to 0.40. The grades were then retuned once: a smaller lift (slightly negative by day and dusk,
-0.007 / -0.008, far short of pass 3's -0.04), a gamma curve to pull the darks down without clipping, and exposure
re-set to bring the brightness back. The captures here are after that retune.

## Measured (0 to 1)

Each cell is % pure black (0,0,0) / darkest-5% (5th percentile of luma) / mean luma. Targets: pure black under 2%,
darkest-5% about 0.02 to 0.04, day brightness about 0.27.

| Shot | v3 | pass 4 first capture | v4 (final) |
| --- | --- | --- | --- |
| `client_dragonfly_chase` | 1.1% / 0.127 / 0.30 | 0.0% / 0.261 / 0.42 | 0.0% / 0.077 / 0.19 |
| `client_dragonfly_closeup` | 1.7% / 0.133 / 0.36 | 0.0% / 0.327 / 0.45 | 0.0% / 0.125 / 0.28 |
| `client_mantis_cam` | 55.8% / 0.000 / 0.16 | 0.0% / 0.147 / 0.29 | 0.0% / 0.011 / 0.10 |
| `client_mantis_closeup` | 5.1% / 0.000 / 0.27 | 0.0% / 0.257 / 0.39 | 0.0% / 0.059 / 0.23 |
| `client_nymph_underwater` | 0.0% / 0.065 / 0.20 | 0.0% / 0.206 / 0.28 | 0.0% / 0.073 / 0.17 |
| `day_pond` | 22.1% / 0.000 / 0.19 | 0.0% / 0.190 / 0.34 | 0.0% / 0.033 / 0.18 |
| `day_wide` | 8.8% / 0.000 / 0.27 | 0.0% / 0.221 / 0.40 | 0.0% / 0.058 / 0.23 |
| `dragonfly_closeup` | 1.9% / 0.151 / 0.36 | 0.0% / 0.311 / 0.45 | 0.0% / 0.137 / 0.29 |
| `dusk_pond` | 0.0% / 0.088 / 0.28 | 0.0% / 0.180 / 0.34 | 0.0% / 0.028 / 0.19 |
| `dusk_wide` | 0.0% / 0.133 / 0.34 | 0.0% / 0.222 / 0.40 | 0.0% / 0.052 / 0.24 |
| `host_dragonfly_chase` | 3.2% / 0.058 / 0.26 | 0.0% / 0.265 / 0.38 | 0.0% / 0.089 / 0.21 |
| `host_nymph_underwater` | 0.0% / 0.066 / 0.20 | 0.0% / 0.206 / 0.28 | 0.0% / 0.074 / 0.17 |
| `host_nymph_underwater_night` | 0.0% / 0.028 / 0.14 | 0.0% / 0.166 / 0.25 | 0.0% / 0.042 / 0.13 |
| `mantis_cam_camouflaged` | 44.9% / 0.000 / 0.17 | 0.0% / 0.185 / 0.33 | 0.0% / 0.020 / 0.18 |
| `mantis_cam_molt` | 45.5% / 0.000 / 0.17 | 0.0% / 0.185 / 0.33 | 0.0% / 0.022 / 0.18 |
| `mantis_cam_night` | 0.0% / 0.007 / 0.07 | 0.0% / 0.095 / 0.13 | 0.0% / 0.010 / 0.08 |
| `mantis_closeup` | 56.7% / 0.000 / 0.14 | 0.0% / 0.152 / 0.33 | 0.0% / 0.017 / 0.17 |
| `night_dragonfly_closeup` | 0.0% / 0.066 / 0.11 | 0.0% / 0.115 / 0.14 | 0.0% / 0.028 / 0.09 |
| `night_mantis_closeup` | 0.0% / 0.013 / 0.09 | 0.0% / 0.098 / 0.14 | 0.0% / 0.007 / 0.05 |
| `night_pond` | 0.0% / 0.020 / 0.11 | 0.0% / 0.099 / 0.15 | 0.0% / 0.010 / 0.06 |
| `night_wide` | 0.0% / 0.045 / 0.10 | 0.0% / 0.111 / 0.17 | 0.0% / 0.020 / 0.08 |
| `player_dragonfly_closeup` | 1.5% / 0.146 / 0.36 | 0.0% / 0.277 / 0.42 | 0.0% / 0.120 / 0.28 |
