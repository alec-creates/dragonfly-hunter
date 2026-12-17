# Style B in-game captures

Captured from a development build of `claude/style-b-env`, host and client on one machine, MarshRun seed `000CY9J`,
weather held calm. Times of day are pinned with `MarshDayCycle.PhaseOverride` (day 0.03, dusk 0.27, night 0.5).

| File | Compare with |
| --- | --- |
| `day_wide.png`, `day_pond.png`, `day_reeds.png` | 06_terrarium_sunrise, 01_dragonfly_chase |
| `dusk_*.png` | 01_dragonfly_chase |
| `night_*.png`, `host_adult_chase_night.png` | 03_mantis_night |
| `host_nymph_underwater.png`, `client_nymph_underwater.png` | 02_nymph_underwater (the nymph camera looks down from above, so this is not the side-on view of the concept) |
| `dragonfly_closeup.png`, `host_adult_chase_day.png`, `client_adult_chase.png` | 01_dragonfly_chase |
| `mantis_closeup.png`, `night_mantis_closeup.png` | 00_mantis_reeds, 05_mantis_grab |

`client_*` shots are the client's own view of the same marsh (the layout hash matched the host's).
