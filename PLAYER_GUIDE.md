# How PHL scores a play

Stats Tooltip 2.08

Scoring is unchanged from 2.07. Servers can now save Puck’s own totals for comparison. Those totals stay separate from the scoreboard, stars and official play log.

## Seven plays from ranked games

Puck and Earlier Tooltip show the original calls. PHL 2.07 shows how we’d score the same plays today. A check means the call matches the review. A cross marks a missed call. Bold text highlights a change in scoring.

| What happened | Puck | Earlier Tooltip | PHL 2.07 |
| --- | --- | --- | --- |
| A shot hits the goalie and rolls in. The shooter takes one swing. | × Two shots on goal and one save | ✓ One shot, one goal | ✓ One shot, one goal |
| A shot hits the post. A teammate shoots the loose puck into the net. | ✓ Two attempts | ✓ Two attempts | ✓ Two attempts. Only the second shot was on target. |
| A goalie gets a stick on a pass across the crease. The pass would have gone wide. | ✓ Pass attempt | × Shot on goal and save | ✓ Pass attempt and a **goalie poke check** |
| A winger receives a pass along the boards and drops it back in under half a second. | × One pass straight to the final receiver | ✓ Two completed passes | ✓ Two completed passes. The winger receives the first and makes the second. |
| A defender knocks the puck off a carrier’s stick. The puck is still about three seconds from goal. | × Shot attempt and block | Both touches recorded. Stick checks were unavailable. | ✓ A **stick check** for the defender |
| Blue #17 Bucky knocks the puck loose. Red #22 recovers it and skates away. | × Blue wins | ✓ Red wins | ✓ Red #22 wins. **Team possession decides the draw.** |
| A player flips the puck over the net and a teammate scores at the buzzer. | × Pass credited to an earlier player | ✓ Pass credited to the player behind the net | ✓ The player behind the net gets the pass. **The goal stays before the next draw** in the play log. |

The replays show 30 frames per second. The game can record several touches between frames. We used the game logs to check touch order.

## Stat definitions

### Possession and defense

**Puck touches**

Puck records a touch when a player’s stick makes contact with the puck. A pass counts as one touch by the passer. A bounce off a body or the boards adds none.

**Individual possession**

Puck starts a player’s possession clock after three taps or a half-second hold. It stops when the player loses control, leaves the ice or play stops. A quick pass can happen before the clock starts.

**Team possession**

Team possession includes each player’s time in control and the time a completed pass spends traveling to a teammate. A one-timer or a quick return pass can confirm the catch. Loose pucks belong to neither side. Each team’s percentage uses the total time both teams had possession.

**Takeaways and turnovers**

When an opponent wins control directly from the carrier or intercepts a pass, the player who lost it gets a turnover and the winner gets a takeaway. A defender already in reach has 0.2 seconds to get a stick on the puck after the loss. A shot, another player’s touch or a loose scramble can end the play.

**Stick checks**

A defender earns a stick check by knocking the puck off the carrier’s stick. The puck must change speed or direction and the carrier must lose control within a quarter second. The defender’s team can earn the check even if the other team gets the puck back.

**Puck battles**

Two opponents contest the same puck. A player can win by gaining control, holding on after the other stick lifts or making a clean outlet pass. If neither wins it cleanly, the battle stays tied.

**Hits**

Puck confirms the hit. The player who delivered it gets credit. The play log also records who took the hit.

### Passing and zone play

**Passes and receptions**

A teammate has six seconds to reach the pass. Taking control, shooting first time or directing the puck to another teammate can all complete it. A short bobble between two sticks in a battle stays part of the battle.

**Goalie exchanges**

A controlled pass back to the goalie and a clean outlet both count. If a hard puck deflects off a teammate into the goalie at close range, the teammate needs control to earn a pass.

**Pass attempts**

Every completed pass counts as an attempt. On a missed pass, the tracker checks the puck’s path and whether a teammate could have reached it, allowing up to half a second of skating.

**Pass breakups and goalie pokes**

A defender earns a breakup by knocking a pass away from a teammate who could have received it. A goalie who does this with the stick also earns a poke check. A pass headed wide leaves save percentage unchanged.

**Zone exits and entries**

A skater who carries the puck across a blue line gets the exit or entry. During a continuous carry, the tracker waits for the puck to clear the line by 15 cm. On a pass, the passer gets the exit and the receiver gets the entry.

### Shots and saves

**Shot attempts**

A shot on target, a blocked shot or a close miss counts as one attempt. A second swing at a rebound starts another attempt.

**Shots on goal**

A goal or a shot the goalie keeps out counts as a shot on goal. A puck that hits the post and stays out counts as a miss.

**Blocks**

A skater earns a block by turning a shot headed into the net wide. For a slow puck still close to the carrier, PHL checks for a stick check first. The exception requires a recent release within two metres, a speed below 12 m/s and more than six metres and two seconds to goal. The defender must knock it loose. This rule applies only to skaters.

**Saves**

A goalie earns a save by keeping out a shot that would have crossed the goal line between the posts. If the same puck rolls in, the goalie allows a goal. If an attacker shoots a rebound, the first save stands. Even a slow puck sliding onto a pad in the crease can earn a save.

**Stick and body saves**

A save goes to the stick or the body. If both make contact at the same instant, it counts once as a body save.

**Shots faced and save percentage**

Shots faced equal saves plus goals allowed while the goalie was in net. Divide saves by shots faced for save percentage. Empty-net goals stay off the goalie’s record.

**Shot location**

The tracker marks shots on goal from the middle of the offensive zone. That area narrows from 11 metres on either side of center at 30 metres of depth to two metres at 40 metres.

**Boards, frame and net**

The play log records the puck’s speed and direction before and after it strikes the boards, posts, crossbar or net. A second impact at the same instant can make the bounce hard to measure.

### Scoring and game records

**Goals and assists**

Puck awards the goal and up to two assists. PHL keeps those credits, including team goals without a named scorer. A goal replaces any provisional save or block on that shot.

**Game winner**

The winner is the goal that put the winning team one ahead of the losing team’s final score. In a 5–2 win, the third goal wins the game.

**Faceoffs**

The team that comes away with the puck wins. Any teammate can secure it by keeping control for 0.2 seconds or completing a pass. The two centers get the win and loss. If play stops while the puck is still loose, the draw stays neutral.

**Ice time and position changes**

Ice time runs while the match clock runs. A substitute starts earning time on entry. A player who goes in net keeps separate goalie and skater minutes.

**Plus and minus**

Each skater on the ice for a goal earns +1 for a goal by their team or −1 for a goal against. Goalie shifts are exempt.

**Three stars**

A skater’s goal earns 70 points and a goalie’s goal earns 175. An assist earns 30, a save 10, a shot on goal 7.5, a block or takeaway 5, a pass or hit 2.5 and a zone entry or exit 1. A turnover costs 5. The winning goal earns 50% extra. A goalie with a shutout and at least one save earns 100 extra. Players on the winning team get a 10% bonus.

**Event order and game time**

PHL records when each play happened, even if the call comes later. The play log keeps a goal before the next draw and the final horn after the last play.

**Team totals and opponent totals**

Team passes include goalie passes. A team’s shots against equal the opponent’s shots on goal. Possession comes from the clock, so a team can lead in touches and trail in possession.

[Export fields](EXPORT_FILE_FORMAT.md) and [scoring tests](QA/ReplayScoring/README.md)
