# Stats Tooltip 2.08 export reference

The server writes an official box score, an event file and an optional Puck comparison to the `stats` folder in its working directory. Join the files by the full prefix, including the server name and UTC game reference. Keep player IDs as strings.

## Upgrading from 1.38

Update both PHLStats importers and the pbp-9 reducer before switching the server. Check that the legacy lineup reader skips `shift`, `control` and `teamtravel` rows. Their blank roster columns carry no lineup information. Preserve those rows in the full event source. A goal with an explicit empty `scorer` counts for its team and gives no player a goal.

Update the server and clients to 2.08. The 2.08 server uses the same scoreboard columns for 2.07 and 2.08 clients. Players still running 1.38 receive an update notice until they update and restart Puck.

## Files

| File | Contents |
| --- | --- |
| `<header>_yyyyMMdd_HHmmss_stats.json` | Final player and team totals, scoring plays, game winner and stars |
| `<header>_yyyyMMdd_HHmmss_playbyplay.csv` | Ordered plays, participant snapshots, control intervals and rink contacts |
| `<header>_yyyyMMdd_HHmmss_gamestats.json` | Puck's independent skater and goalie totals for comparison |

`FileHeaderName` follows the server name unless `UseCustomFileHeaderName` is enabled. A game needs at least one play. With the default `EnableExportLimit`, regular, manual and early exports need eight distinct player IDs and 300 qualifying events. As in 1.38, a puck battle contributes two rows, one per participant. Both IDs count toward the player minimum. Retracted calls, the final horn, incomplete pass attempts, breakups, pokes, stick checks, rink impacts and time intervals do not qualify. `SaveEOGJSON` defaults to true. If it is false the server writes just the event CSV.

Set `SaveGameStatsJSON` to `false` in `oomtm450_stats_serverconfig.json` to turn off comparisons. The default is `true`, including for existing configurations that omit it. The comparison requires `SaveEOGJSON` and a successful official JSON and CSV export. No additional CSV, pointer file, per-tick tracker or upload is involved. Every server can use this feature offline.

A manual snapshot closes the file with a temporary horn. The live game continues without that row. A natural finish announces success when both official writers succeed. If either fails, the server can try again before returning to warmup or beginning another game. Comparison failures are logged separately and leave the official result intact.

## Comparing Puck and Tooltip

Use only `*_stats.json` and `*_playbyplay.csv` for standings and player pages. Keep the separate `*_gamestats.json` for review. It uses the historical `source: "game"` format, one row per Steam ID and team, with native `skater` and `goalie` splits. A team switch can give a player two rows. `isSnapshot` marks an interim manual export. A final export replaces it. `resultSource` is `gameResult` when Puck supplied the outcome and `playerTotals` when the score had to be reconstructed. The latter cannot establish a forfeit or uncredited goal.

Run the offline comparison after collecting the files. It accepts a directory or one official JSON file.

```powershell
python QA/ReplayScoring/compare_stats.py path/to/stats
```

Each JSON line identifies a game and reports per-player differences, including cases where team totals agree. The script combines a player's stints, lists missing players separately, and skips snapshots. A mismatch is a reason to review the play. It cannot establish who was right or locate the exact touch. Use the play log, native server events and replay together. Optional `--replays index.json` adds full-game links given a JSON object mapping each full filename prefix to a 64-character PHL replay hash. No site connection is required.

## Box score

The root contains `players` and `teamStats`. The JSON is the official Tooltip box score. Use the CSV for timing and subsequent analysis. A completed pass replaces its original touch row. A single play can also produce a shot, a goalie response or two perspectives of a battle.

### Player fields

| Keys | Meaning |
| --- | --- |
| `steamId`, `name`, `team`, `position` | Identity and primary role. Team is Blue, Red or spectator. A player can change roles within one game. |
| `goals`, `assists`, `sog`, `shotAttempts`, `homePlateSogs` | Official scoring credit, shots on goal, all attempts and the location subset of shots on goal |
| `passes`, `passAttempts`, `passBreakups`, `pokeChecks` | Completions, completions plus credible misses, disruptions of passes and the goalie stick subset |
| `stickChecks`, `hits`, `blocks` | A disrupted carrier, a Puck-confirmed hit and a skater taking a shot off target are separate actions. |
| `turnovers`, `takeaways` | One charged loss per credited takeaway. The defender must secure control. |
| `puckTouches`, `possessionTimeSeconds`, `timeOnIce` | Stick contacts and two clocks. The durations are seconds rounded to one decimal. |
| `distanceSkated`, `goalieDistanceSkated` | Metres measured by Puck while playing. The first includes both roles. The second is the goalie portion. Omission means no measurement or no goalie stint. |
| `goalieTimeOnIce`, `goaliePasses`, `goaliePossessionTimeSeconds` | Portions earned while in net. The player totals already include them. The optional `timeOnIceSource` gives `native` or `roster` when shift timing is unavailable. |
| `faceoffWins`, `faceoffLosses`, `puckBattleWins`, `puckBattleLosses` | Individual outcomes. Undecided contests do not add a loss. |
| `exits`, `entries` | Controlled defensive zone exits and offensive zone entries |
| `plusMinus` | Skater shifts at goals. Goalie-only lines can omit this field. |
| `shotsFaced`, `saves`, `goalsAllowed`, `saveperc` | Goaltending. Shots faced equal saves plus goals charged while that goalie was in net. The rate is a fraction and is stored as zero with no shots. Display no attempts as unavailable. |
| `bodySaves`, `stickSaves`, `homePlateShotsFaced`, `homePlateSaves` | Body plus stick saves equal saves. The location totals overlap these counts. |

Read the optional keys on mixed-role lines. An empty-net goal can earn an attacking shot without a shot faced for a goalie. A team goal can have no credited shooter.

### Team fields

Add `blue` or `red` directly to each suffix. For example, `blueTeamPossessionTime` is a number of seconds. Team possession includes confirmed teammate travel. Divide each team’s time by both credited times combined. Unclaimed seconds stay out of the denominator.

| Category | Suffixes |
| --- | --- |
| Shooting | `TeamSogs`, `TeamSogsAg`, `ShotAttempts`, `HomePlateSogs` |
| Passing | `TeamPasses`, `TeamPassesAg`, `PassAttempts`, `PassBreakups`, `PokeChecks` |
| Defense | `StickChecks`, `Hits`, `Blocks`, `Takeaways`, `Turnovers` |
| Contests | `FaceoffsWon`, `FaceoffsLost`, `PuckBattleWins` |
| Transitions | `DZExits`, `DZExitsAllowed`, `OZEntries`, `OZEntriesAllowed` |
| Possession | `TeamPossessionTime`, `TeamPossessionTimeAg` |

The `Ag` and `Allowed` values mirror the other side. Team passes include goalies. Do not add poke checks to pass breakups a second time.

| Other teamStats keys | Contents |
| --- | --- |
| `goals[]` | Each event has `gameTime` in elapsed seconds, `period`, scoring `team`, `scorer`, `primaryAssist`, `secondaryAssist`, `goalieId`, `emptyNet` and `gwg`. An uncredited player can be blank. |
| `gwg` | The scorer ID of the winning goal if credited. Use the goal flag when the winning team has a goal without an individual scorer. A tie has no winning goal. |
| `stars[]` | `Key` is the rank and `Value` is the player ID. The final scoreboard and exported stars use the same box score, including players who left. Equal scores sort by player ID. |
| `gameTimeMinutes` | Recorded match length in minutes, including early endings and overtime |
| `modVersion`, `gameReferenceId` | The writer version and the same reference as the CSV. Preserve the full file prefix across servers. |
| `result` | When Puck supplies a matching final result, `winner`, `blueScore`, `redScore` and `forfeit` describe the official finish. The opponent of the forfeiting side wins even if behind on the scoreboard. No deciding goal is invented. An early snapshot can lack this object. |

## Event file

Read UTF-8 with optional BOM. Skip the `sep=,` line. Parse the header by name with a CSV reader. Some fields contain quoted commas. Legacy spreadsheet formatting can wrap a long ID as `="12345678901234567"`. Treat the digits as text. Split roster fields on semicolons and normalize each ID separately.

The first 28 columns retain their positions. The current file has 36 columns. A blank can mean unknown or inapplicable. Do not fill missing observations from older versions with zero.

| Columns in order | Interpretation |
| --- | --- |
| 1–4 `gameReferenceId`, `id`, `period`, `gameTime` | The game reference, zero-based row ID, game period and elapsed game seconds to three decimals |
| 5–8 `team`, `teamInPossession`, `currentPlayInPossession`, `scoreState` | Event side, confirmed sequence side and index, and the score with the event side first. The sequence is a hint. For exact control use the intervals. |
| 9–12 `name`, `zone`, `outcome`, `flags` | Lowercase event name, `dz`, `nz` or `oz` from the acting side, outcome and optional details |
| 13–15 `xCoord`, `yCoord`, `zCoord` | World position in metres. Ordinary player rows round to a tenth. Y is height. Blue attacks toward negative Z. |
| 16–18 `playerJersey`, `playerPosition`, `playerName` | Player details when available |
| 19–21 `forcemagnitude`, `PlayerSpeed`, `PuckVelocity` | Legacy magnitude field, player speed in km/h and puck speed in m/s. The legacy field uses velocity magnitude on ordinary player rows. It cannot measure force or impulse. |
| 22 `playerReferenceSteamID` | Acting player, blank where no individual receives credit |
| 23–25 `teamForwardsSteamID`, `teamDefencemenSteamID`, `teamGoalieSteamID` | On-ice lineup for the event side. Blank observations cannot establish an empty net on their own. |
| 26–28 `opposingTeamForwardsSteamID`, `opposingTeamDefencemenSteamID`, `opposingTeamGoalieSteamID` | Other side at that play |
| 29–30 `localX`, `localZ` | Sheet-relative coordinates on translated ice. Fall back to the corresponding world coordinate independently. The blue lines are at ±13.11 m. |
| 31–33 `vx`, `vy`, `vz` | Selected puck velocity vectors in m/s. Releases use outgoing motion. Rink impacts use incoming motion. |
| 34–36 `nativeControl`, `lossReason`, `sourceGameTime` | Confirmed control marker `1`, the reason when known and an optional original time in seconds for a clock correction |

### Order and timing

Within a game, read by numeric `id`. The exporter orders by period, draw, play time and capture order. The final game marker comes last. A delayed save uses impact order. A pass uses its actual release. Roster and time follow the play that earned the credit.

The visible clock can resume on a whole second or hold at zero during a live play. The exporter keeps `gameTime` nondecreasing and fills `sourceGameTime` when the original event time differs by at least half a millisecond. Use the source value for intervals within the same play. Sorting the entire game by it can move events across a restart. A 30 fps replay cannot settle ties between physics steps.

### Reading the rows

| Name | How to count it |
| --- | --- |
| `faceoff`, `faceoffoutcome` | The draw marker begins a new play. The participants get opposite outcomes when the first team gains control, otherwise both are neutral. |
| `touch`, `pass` | Each is one stick touch. A confirmed pass replaces the sender’s touch and is a successful attempt. A neutral touch can precede a later confirming play by the same receiver. A `deflection` can leave a shot live. |
| `passattempt` | A failed attempt only. Its separate observation leaves the original touch available. Sum with successful passes for all attempts. |
| `passbreakup`, `pokecheck` | A disrupted feed. The flag records stick, body or mixed contact followed by `\|from=N` linking a failed attempt. Goalie stick pokes count once in the breakup total. A confirmed save takes precedence. |
| `control` | One interval per gain with `end=<seconds>\|ms=<duration>` in flags. Sum the measured milliseconds for individual control. Clock stoppages can make subtraction inaccurate. The row intentionally omits a roster. |
| `teamtravel` | Team-only time confirmed by a teammate. The sender is in the player column. Flags are `end=<seconds>\|ms=<duration>\|to=<receiver>`. Add `ms` to the side’s control milliseconds once. Neither player gets these seconds. |
| `shift` | One continuous stint for a player, team and role. `playerPosition` is `S` or `G`, as on a control row. Use `ms` in the flags for the duration, even when the visible clock restarted on a whole second. The interval carries no roster snapshot. |
| `stickcheck` | `stick\|from=N` references the opponent’s controlled touch. A meaningful stick disruption and loss within 0.25 seconds can qualify even if nobody gains possession. |
| `turnover`, `takeaway` | Adjacent losing and winning perspectives at confirmation. A change of controller alone is insufficient. |
| `puckbattle` | Two adjacent rows make one contest. Count a successful and failed pair once, or leave two neutral rows undecided. |
| `shot` | One attempt per row. Outcomes are `missed`, `blocked`, `on net` or `goal`. The last two earn shots on goal. `HomePlate` and `Outside` refer to the origin. |
| `block`, `save` | Companion responses. Count a successful save once using `Body` or `Stick`. A failed stop is excluded. No additional shot is implied. |
| `goal`, `owngoal` | Count each goal once. An own goal names the conceding side in the CSV. The JSON always names the scoring side. Read `goalie=<id>` or `empty` and optional `a1=<id>` and `a2=<id>` credits in the pipe-delimited flags. |
| `hit` | Count the successful initiator once. The receiver is the other perspective. |
| `rinkimpact` | A surface observation with no acting player or roster. See below. |
| `gameend` | The flags `feeds1\|zones1\|spans1\|goals1` signal pass, zone, interval and goal coverage, including zero counts. A known result adds `winner`, `blue` and `red` values, plus `forfeit` when applicable. |

For control, travel and shift intervals use the elapsed fields for replay positioning and sum `ms` for duration. The JSON rounds player clocks once to tenths. Each CSV duration rounds to the nearest millisecond. The three interval types do not create touches, takeaways or lineup changes in the legacy SQL table.

A slow loose handle can point toward goal without being a shot. The special case requires an active controller, a recent release under two metres from the defender, a slow path more than six metres and two seconds from goal, a measured stick impulse and prompt loss. A chance already recorded as a shot stays a shot. A goalie stop follows the ordinary goal-mouth test. Keep both genuine touches when a loose puck brushes the original carrier again.

### Zone flags

Use comma-separated `DZExit` and `OZEntry` tokens on confirmed touches and passes. A pass exit belongs to the passer with `passOut`. A pass entry belongs to the receiver with `passIn`. Count each flag once. On a continuous hold the puck must clear the line by 15 cm with the blade still touching. The release and new contact positions use the exact line.

When measured during a hold, `exitAt=<seconds>` or `entryAt=<seconds>` gives the crossing time. This can precede a later pass release or follow the start of the touch. Retain both times. Without a measurement, the endpoints can only bound the crossing.

### Rink contacts

Read the pipe-separated fields in this order.

```text
surface|outX|outY|outZ|normalX|normalY|normalZ[|shared][|scored]
```

Surfaces include `boards`, `post`, `crossbar`, `frame` and `net`. The game can label an overhead barrier as boards. PHLStats uses the height and normal to separate it. A shared step may include another impulse. Retain the velocities, but skip isolated reflection estimates. A scored contact can follow a goal by up to half a second. No rink impact creates player credit by itself.

## Verification

Use `python tooltip_audit.py <prefix>_stats.json` in the website checkout with both files side by side. The audit reads the companion CSV, checks the reference, recalculates counts and clocks, and returns a nonzero status on a difference. Puck’s integrated distance, player identity and fallback minutes remain box-score facts. Event sampling cannot reconstruct every movement or a missing shift.

The [replay scoring tests](QA/ReplayScoring/README.md) exercise the scoring rules and export order. Keep derived shot assists, recoveries, interception links and rush classifications on the analysis side so the raw CSV can be reprocessed.
