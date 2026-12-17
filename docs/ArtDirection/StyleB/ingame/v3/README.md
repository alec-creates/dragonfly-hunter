# Style B in-game screenshots, pass 3

Captured from a development build of MarshRun at 1600x900, seed 000CY9J (layout hash 81110E38BED68626, unchanged by
the new dressing), with a host and a client on one machine. Day, dusk and night are day-cycle phases 0.03, 0.25 and
0.5. The capture hides the threat feedback's predator vignette and red colour filter (gameplay state, not the style).

| File | What it shows |
| --- | --- |
| `day_*.png`, `dusk_*.png`, `night_*.png` | Wide and pond views at each time of day (host) |
| `mantis_cam_molt.png`, `mantis_cam_camouflaged.png`, `mantis_cam_night.png`, `client_mantis_cam.png` | The playable mantis camera right after the molt, camouflaged, at night, and on the client |
| `mantis_closeup.png`, `night_mantis_closeup.png`, `client_mantis_closeup.png` | Mantis from a low side angle |
| `dragonfly_closeup.png`, `night_dragonfly_closeup.png`, `client_dragonfly_closeup.png`, `player_dragonfly_closeup.png` | Dragonfly from a low side angle |
| `host_nymph_underwater.png`, `client_nymph_underwater.png`, `host_nymph_underwater_night.png` | Nymph in the sunken pond with the closer, lower camera |
| `host_dragonfly_chase.png`, `client_dragonfly_chase.png` | The dragonfly chase camera |

The nymph, chase and `player_` shots come from a run with a dragonfly lineage; everything else from a mantis run.

## Measured against the concepts (0 to 1)

Brightness is mean luma, darkest-5% the 5th percentile of luma, saturation the mean HSV saturation, contrast the
standard deviation of luma.

| Shot | Concept | v2 | v3 |
| --- | --- | --- | --- |
| day_wide brightness | 0.27 | 0.46 | 0.27 |
| day_wide darkest-5% | 0.04 | 0.25 | 0.00 |
| day_wide saturation | 0.51 | 0.60 | 0.55 |
| dusk_wide brightness / saturation | 0.27 / 0.52 | 0.31 / 0.60 | 0.34 / 0.63 |
| night_wide saturation | 0.56 | 0.85 | 0.55 |
| mantis close-up saturation | ~0.5 | 0.89 | 0.24 (day), 0.60 (client), 0.55 (night) |
| dragonfly close-up saturation | ~0.5 | 0.75 | 0.47 |
| underwater brightness | 0.19 | 0.40 | 0.20 |
| underwater contrast | 0.13 | 0.03 | 0.10 |
| underwater saturation | 0.41 | 0.61 | 0.55 |
