# Stats Tooltip 2.07 regression checks

Run from the Stats Tooltip folder on Windows with Python 3.10 or later, the .NET 9 SDK and the Puck B1572 managed files. The runner uses the Python standard library. It builds only the offline test executable and does not open Puck or contact any service.

```powershell
python -X utf8 QA/ReplayScoring/verify.py
```

For the importer round trip, use the full workspace and point the extra argument to the folder containing `pbp_analytics.py`.

```powershell
python -X utf8 QA/ReplayScoring/verify.py --site "../../../Server & SQL Files"
```

## What the checks establish

- The tests compile the same C# scoring, timing, collision, queue-card and wire helpers used in the mod. Assertions cover boundaries, cancellation, duplicates, shot paths, packet sizes, subscription compatibility and allocations.
- Five archived fixtures use game-local player numbers. They combine native controller changes, replay contacts and release estimates. Individual time is checked against independent sums clipped to play. The team clock includes confirmed travel and cannot exceed game duration. These fixtures alone cannot prove an intent to pass.
- The frozen pack includes 129,534 order inputs from 138 games, 28,268 playback events from 25 games and 4,171 flight spans. The optional site check reverses the clock inputs before normalization, verifies the event IDs and checks the reconstructed source clock. The flight test allows a collision with the ceiling to remain an outlier.
- 1,152 blade trials replay the two orders of the contact and impulse callbacks. The 4,319 isolated decisions test stops, blocks, disruptions and the receiver's part of a pass. The target flags are from the Puck Practice tests. A future game update can change goal geometry or physics, so repeat those in-engine measurements before accepting a new reference set.
- The runner reports agreement with 46 visual calls separately from regression against 2.07. The visual labels are fixed. The baseline agrees on 15 of 15 goalie contacts, 14 of 15 block decisions and 16 of 16 conditional receptions. Four unclear contacts stay ungraded. The 10 draw and 10 goal clips are reviewed separately on the dashboard. The sample was selected to exercise conflicts and is unsuitable for estimating an overall accuracy percentage.

The remaining disagreement is **h47**, Elite Ranked 703, period 3 at 2:47.7. The puck reaches the goalie. The pre-contact launch went in during a solo test and the next path missed. That supports a block, but the defender and shooter overlap within one replay frame. Keep the original visual judgment for future review.

## Updating the sample

`Fixtures/review-2.07.zip` contains numerical observations and game-local IDs. `baseline.csv` and `grip-baseline.csv` record the accepted implementation. `review.csv` records independent calls. These files have separate roles. A changed model decision should prompt a film review even if many other cases still agree. The runner checks the archive digest before unpacking to a temporary folder.

The public fixtures contain measurements and game-local player numbers. Replays and the internal review tools stay outside this test pack. Preserve the old pack when comparing releases.

For focused tests, run `dotnet run --project QA/ReplayScoring -c Release -- --bench`. For possession checks alone, use the five TSV inputs in `Fixtures` with `--possession`.
