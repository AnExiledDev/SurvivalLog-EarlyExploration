# Early Exploration settings

Settings live in `BepInEx\config\com.dev.survivallog.earlyexploration.cfg`, created the first time the game starts with the mod. Change them in game on the Mod Manager's Mods screen, where they take effect at once, or edit the file while the game is closed. Delete the file to get the defaults back.

## Zones

Each setting is the day the zone opens on the exploration map. Days count the way the game shows them: 1 is the first day after the disaster. Leave a setting at 0, the default, and the zone opens when it normally does. The highest value is 100.

| Setting | Default | Zone | Normally opens |
| --- | --- | --- | --- |
| `HardwareStore` | `0` | Hardware Store | Day 5 |
| `DesertedSupermarket` | `0` | Deserted Supermarket | Through the story, not before day 5 |
| `AbandonedSchool` | `0` | Abandoned School | Through the story |
| `AbandonedHospital` | `0` | Abandoned Hospital | Day 32 |
| `TechCompany` | `0` | Tech Company | Through the story |
| `OutskirtsSupplyBase` | `0` | Outskirts Supply Base | Day 55, only in saves on the Winter Rules |

A zone the story opens is opened on your day, even if the story hasn't got there yet. If you pick a day later than the zone normally opens, it stays closed until that day, even after the story has opened it.

Opening a zone early doesn't change what a trip there needs. The travel time and any items you must bring are the same as normal.

Setting a zone back to `0` brings back its normal opening day, but a story lock this mod already lifted in a save stays lifted.

The Outskirts Supply Base never opens in saves on the Autumn Rules, so `OutskirtsSupplyBase` does nothing there. You can still go there only once a day.

The zone settings work for the Veteran too. His zones normally open through his Combat Plan (the Hardware Store once his Drone has scouted it), and a day you set opens them then if his Combat Plan hasn't yet. A later day can't keep one closed for him, since his trips skip the day check. `OutskirtsSupplyBase` doesn't change his runs: the base opens through his story, and opening it early would skip the Anti-Jamming Module part. The Exploration Tool and Repair Workbench events aren't started for him, since he can leave the shelter from the start.

The zone settings don't apply to endless and challenge runs, or to the Kitten's runs.

## TechCompany

Both settings are off by default and work in every run, story and endless alike.

| Setting | Default | What it does |
| --- | --- | --- |
| `MoreThanOneVisitADay` | `false` | Lets you go to the Tech Company more than once a day. Normally a second trip on the same day is refused with "You have already been here today. Come back tomorrow." |
| `NoBadge` | `false` | The turnstiles in the Tech Company open without a Staff Badge. |

The turnstiles' tip still tells you to swipe a badge, even when you don't need one.
