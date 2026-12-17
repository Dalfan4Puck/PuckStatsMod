using System;
using System.Reflection;
using System.Linq;
using StatsTooltip;
using UnityEngine;

static void Check(string name, bool result) {
    if (!result) throw new Exception(name);
    Console.WriteLine("PASS  " + name);
}
if (args.Length == 2 && args[0] == "--flight") {
    FlightTests.Audit(args[1]);
    return;
}
if (args.Length == 3 && args[0] == "--clocks") {
    ReplayClocks.Run(args[1],args[2]);
    return;
}
Check("the three-stick scrum in the corner stays a battle when the puck rises",
    FeedRules.StillContested(true,false,5d/30,new(13.12f,.34f,-45.13f),new(12.84f,.66f,-45.13f)));
Check("the 3115 goalie and skater reach into the same scramble",
    FeedRules.StillContested(true,false,.1,new(-3.07f,.31f,-39.25f),new(-3.35f,.78f,-39.44f)));
Check("controlled handoffs, uncontested drops and separated passes remain eligible",
    !FeedRules.StillContested(true,true,.1,default,new(.1f,0,0)) &&
    !FeedRules.StillContested(false,false,.1,default,new(.1f,0,0)) &&
    !FeedRules.StillContested(true,false,.1,default,new(.4f,0,.3f)) &&
    !FeedRules.StillContested(true,false,.26,default,new(.1f,0,0)));
Check("3115 defender tip to own goalie in third overtime is not a completed pass",
    ScoringRules.Parry(PlayerTeam.Red,false,false,4d/30,-37.05f,-22.09f,26.4f*26.4f));
Check("the same uncontrolled deflection mirrors at the other end",
    ScoringRules.Parry(PlayerTeam.Blue,false,false,.19,37,22,690));
Check("controlled back passes, outlets, slow feeds and distant contacts stay eligible",
    !ScoringRules.Parry(PlayerTeam.Blue,true,false,.2,37,22,690) &&
    !ScoringRules.Parry(PlayerTeam.Blue,false,true,.2,37,22,690) &&
    !ScoringRules.Parry(PlayerTeam.Blue,false,false,.2,37,-22,690) &&
    !ScoringRules.Parry(PlayerTeam.Blue,false,false,.2,37,5,25) &&
    !ScoringRules.Parry(PlayerTeam.Blue,false,false,.6,37,22,690) &&
    !ScoringRules.Parry(PlayerTeam.Blue,false,false,.2,23,22,690));
FlightTests.Check(Check);
if (args.Length == 3 && args[0] == "--review") {
    ReviewCases.Run(args[1],args[2]);
    return;
}

{
    var game = new ExportActivity();
    for (int i=0; i<298; ++i) game.Record((i%7).ToString());
    game.Record("7");
    Check("299 events stay below the limit even with eight players", !game.MeetsLimit && game.Players==8);
    game.Record("0");
    Check("both battle participants can bring a game to 300", game.MeetsLimit && game.Events==300 && game.Players==8);
    var shortRoster = new ExportActivity();
    for (int i=0; i<300; ++i) shortRoster.Record((i%7).ToString());
    shortRoster.Record("");
    shortRoster.Record(null);
    Check("anonymous plays and repeats cannot supply the eighth player", !shortRoster.MeetsLimit && shortRoster.Players==7);
}

{
    Check("only public Steam ID format accepted for PHL lookup",QueueRecord.ValidId("76560000000000000") &&
        !QueueRecord.ValidId(null) && !QueueRecord.ValidId("7656000000000000/") &&
        !QueueRecord.ValidId("Bot") && !QueueRecord.ValidId("765600000000000000"));
    var row = QueueRecord.Parse("""{"season":5,"skater":{"Elite":[0,5],"Ranked":[5,4],"Other":[99,1]},"goalie":{"Ranked":[10,2]}}""",3);
    Check("queue record respects role, order, decided games and five minute expiry",
        row.Skater[0]=="S5 Ranked   5-4   55.6%" && row.Skater[1]=="S5 Elite   0-5   0.0%" &&
        row.Skater[2]==null && row.Goalie[0]=="S5 Ranked   10-2   83.3%" && row.Expires==303);
    row = QueueRecord.Parse("""{"season":5,"skater":{"Elite":[-1,5],"Ranked":[0,0],"Advanced":["12",1]},"goalie":{}}""",0);
    Check("no unsafe text or fabricated records",row.Skater[0].Contains("No skater") && row.Goalie[0].Contains("No goalie"));
    foreach (string bad in new[]{ null, "<html>", "{}", "[]", new string('[',1025),
             """{"season":5,"skater":{"Ranked":[[[2]]]},"goalie":{}}""", """{"season":5,"skater":{},"goalie":{}}false""" })
        Check("failed or malformed queue reply cools down",QueueRecord.Parse(bad,31).Expires==61);
}
var iceTime = new System.Collections.Generic.Dictionary<string, double> { ["t"] = 18.5 };
var fallback = new RosterClock(iceTime);
var shift = new RosterRole();
{
    var shifts = new ShiftClock();
    var result = new System.Collections.Generic.Dictionary<string, double> {
        ["full"] = 905.652344, ["fallback"] = 19.1
    };
    shifts.Set("warmup", true, 0);
    shifts.Start();
    shifts.Set("full", true, 0);
    shifts.Set("full", true, 12.25);
    shifts.Set("split", true, 0);
    shifts.Set("split", false, 27.125);
    shifts.Set("split", false, 27.25);
    shifts.Stop(300);
    shifts.Set("replay", true, 300);
    shifts.Start();
    shifts.Set("full", true, 300);
    shifts.Set("split", true, 304.25);
    shifts.Stop(600);
    shifts.Start();
    shifts.Set("full", true, 600);
    shifts.Stop(900);
    shifts.ApplyTo(result, 900);
    Check("zero on the clock stops quiet shifts at 900 even if physics ran longer", result["full"]==900);
    Check("substitution and return count live intervals exactly once", result["split"]==322.875);
    Check("ignore replay actors and keep fallback for unknown shifts", result.Count==3 && result["fallback"]==19.1);
    shifts.Start();
    shifts.Set("full", true, 900);
    shifts.Set("relief", true, 901.25);
    shifts.ApplyTo(result, 902);
    shifts.ApplyTo(result, 902);
    Check("early OT and repeated reads during an open shift",result["full"]==902 && result["relief"]==.75);
    shifts.Stop(902.5);
    shifts.ApplyTo(result, 902.5);
    Check("final phase close completes the same shift",result["full"]==902.5 && result["relief"]==1.25);
    shifts.Reset();
    result.Clear();
    shifts.ApplyTo(result, 30);
    Check("shift clock resets at a new game", result.Count==0 && !shifts.Running);
    shifts.Start();
    var first=shifts.Set("D",true,1,PlayerTeam.Blue,false);
    Check("play event on the same shift does not allocate a second interval",
        shifts.Set("D",true,1.1,PlayerTeam.Blue,false)==null);
    var relief=shifts.Set("D",true,11,PlayerTeam.Blue,true);
    var other=shifts.Set("D",true,16,PlayerTeam.Red,true);
    Check("position change keeps the skater shift",!first.Goalie && first.Seconds(40)==10 &&
        relief.Goalie && relief.Seconds(40)==5);
    Check("change of team starts a fresh goalie interval",other.Team==PlayerTeam.Red && other.Seconds(17)==1);
    shifts.Stop(18);
    shifts.ApplyTo(result,20);
    Check("shift totals include all three stints once",result["D"]==17 && other.Seconds(40)==2);
}
{
int encodes=0;
var line = new RosterGroup(id => { ++encodes; return "["+id+"]"; });
line.Start(); line.Add("12"); line.Add("13"); string original = line.Finish();
line.Start(); line.Add("12"); line.Add("13");
Check("roster reuses the same immutable field", object.ReferenceEquals(original,line.Finish()) && encodes==2);
line.Start(); line.Add("12"); line.Add("14");
Check("substitution and historical roster stay distinct",line.Finish()=="[12];[14]" && original=="[12];[13]");
line.Start(); line.Add("14");
Check("roster after a departure",line.Finish()=="[14]");
line.Start(); Check("empty net clears roster field",line.Finish()=="");
}
shift.Observe(PlayerTeam.Blue, "G", 4, "name");
shift.Observe(PlayerTeam.Blue, "G", 6, "name");
shift.Observe(PlayerTeam.Red, "LW", 8, "name");
shift.Observe(PlayerTeam.Red, "RD", 7, "display");
Check("team tie keeps initial team", shift.Team == PlayerTeam.Blue && shift.LastName == "display");
Check("primary goalie and most recent tied skater position", shift.Position(false) == "G" && shift.Position(true) == "LW");
fallback.Sample(2, "=\"a\";=\"t\"", null, "g", "b", "", "");
fallback.Sample(4, "", "", "", "", "", "");
fallback.Sample(5, "b", null, "", "=\"a\";=\"t\"", "a", "g");
fallback.Sample(7, "b", "", "", "t", "", "g");
fallback.Sample(9, "t", "", "", "", "", "");
fallback.Sample(12, "t", "a", "new", "", "", "");
fallback.Finish(14);
Check("native ice time takes precedence", iceTime["t"] == 18.5);
Check("swapped rosters, missing fields, duplicate role, departure and return",
    iceTime["a"] == 9 && iceTime["g"] == 9 && iceTime["b"] == 9 && iceTime["new"] == 2 && iceTime.Count == 5);
Check("a landing pass without a lateral disruption is not a breakup",
    !FeedRules.Disrupted(new(6, -16, 0), new(6, 2, 0)));
var window = new ScoreContactWindow();
var goalOrder = new[] { "Red", "Red", "Red", "Red", "Blue", "Blue", "Blue" };
Check("3111 fourth Red goal holds after three Blue replies",
    ScoringRules.Winner(7, i => goalOrder[i]) == (PlayerTeam.Red, 3));
Check("no GWG on tied game", ScoringRules.Winner(2, i => i == 0 ? "Blue" : "Red") == (PlayerTeam.None, -1));
Check("uncredited winner occupies its own goal slot", ScoringRules.Winner(1, i => "Blue") == (PlayerTeam.Blue, 0));
GripTests.Check(Check);
if (args.Length == 3 && args[0] == "--grip") {
    GripTests.Replay(args[1],args[2]);
    return;
}
Check("Practice bank and post duplicates are separating",
    RinkContact.Impact(-20.408f,new(9.156f,0,0)) && !RinkContact.Impact(4.069f,default) &&
    RinkContact.Impact(-18.583f,new(0,0,6.948f)) && !RinkContact.Impact(0,default));
window.Enter(GamePhase.Play, 10);
window.Enter(GamePhase.RedScore, 11);
window.Enter(GamePhase.RedScore, 11.35);
Check("post-goal net window cannot extend or leak into faceoffs",
    window.Allows(GamePhase.RedScore, 11.07) && !window.Allows(GamePhase.RedScore, 11.6)
    && !window.Allows(GamePhase.FaceOff, 11.08));
window.Enter(GamePhase.FaceOff, 11.08);
window.Enter(GamePhase.BlueScore, 11.09);
Check("score without live play cannot open impact window", !window.Allows(GamePhase.BlueScore, 11.1));
Check("front frame axes and unknown geometry", RinkContact.Frame(1) == "post" &&
    RinkContact.Frame(0) == "crossbar" && RinkContact.Frame(2) == "frame" &&
    RinkContact.Frame(-1) == "frame");
Check("ignore resting puck noise", !RinkContact.Moving(new(.02f, 0, 0)) &&
    RinkContact.Moving(new(.12f, 0, 0)));
var sample = new RinkContact("boards", new(119.75f, .073f, -25), new(19.75f, .073f, -25),
    new(10, -.5f, -4), new(-7.5f, .3f, -4), new(-1, 0, 0));
var priorCulture = System.Globalization.CultureInfo.CurrentCulture;
System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
string impactRow = sample.Csv("test", 1, 2, 3.125f, false);
System.Globalization.CultureInfo.CurrentCulture = priorCulture;
var cells = impactRow.Split(',');
Check("neutral impact preserves CSV and leaves optional clock empty", cells.Length == 36 && cells[35]=="" && cells[3] == "3.125" &&
    cells[8] == "rinkimpact" && cells[11] == "boards|-7.5|0.3|-4|-1|0|0" &&
    cells[12] == "119.75" && cells[13] == "0.073" && cells[14] == "-25" &&
    cells.Skip(15).Take(13).All(s => s == "") && cells[28] == "19.75" &&
    cells[29] == "" && cells[30] == "10" && cells[31] == "-0.5" && cells[32] == "-4");
Check("shared contacts keep raw vectors and shared flag",
    sample.Csv("test", 1, 2, 3.125f, true).Split(',')[11].EndsWith("|shared"));
if (args.Length == 2 && args[0] == "--impact")
    System.IO.File.WriteAllText(args[1], impactRow);

// B1572.5 stock MouthBounds and damping measured by the Practice probe.
// This is the detector plane. The viewer paints the goal line farther forward.
static bool OnTarget(Vector3 p, Vector3 v) {
    float sign = Math.Sign(p.z);
    var goal = (GoalMouth)Activator.CreateInstance(typeof(GoalMouth),
        BindingFlags.NonPublic | BindingFlags.Instance, null, new object[] {
            new Bounds(new Vector3(0, .80108f, sign * 40.25924f), new Vector3(3.2745f, 1.6039f, .048f)),
            new Vector3(0, 0, -sign) }, null);
    var t = new PuckTrajectory(p, v, 0.3f, new Vector3(0, -9.81f, 0));
    var cross = typeof(PuckReleaseClassifier).GetMethod("TryGetGoalLineCrossing",
        BindingFlags.NonPublic | BindingFlags.Static);
    object[] args = { goal, t, default(Vector3) };
    return (bool)cross.Invoke(null, args) && goal.IsWithinOpening((Vector3)args[2], 0);
}

// NA Ranked 3126. Red LW releases, the Blue goalie cuts the lane, and
// Red C touches the puck two samples later. The last point is a proxy for
// receiver reach in this recording, which lacks the live StickPositioner.
Vector3 feedIn = new(-21.0255f,0,3.6102f), feedOut = new(-15.842f,0,-5.2083f);
Vector3 goaliePoint = new(-.6472f,.122f,37.9088f);
Vector3 nextRed = new(-1.5837f,.0311f,37.3546f);
float ahead = Vector3.Dot(nextRed-goaliePoint,feedIn.normalized);
Check("3126 tick 9472 directed release reaches goalie",
    FeedRules.InFlight(13d/30, new(9.2356f,.122f,35.7883f), goaliePoint, feedIn));
Check("3126 tick 9472 changes the path, receiver nearby",
    FeedRules.Disrupted(feedIn,feedOut) && FeedRules.Ahead(ahead) &&
    (nextRed - goaliePoint - feedIn.normalized*ahead).sqrMagnitude < 1);
Check("grazes and incidental slow touches", !FeedRules.Disrupted(feedIn,feedIn*.97f)
    && !FeedRules.Disrupted(new(1,0,0), new(-2,0,0)));
Check("a stop, reversal and sharp turn disrupt a feed",
    FeedRules.Disrupted(feedIn, default) && FeedRules.Disrupted(feedIn, -feedIn)
    && FeedRules.Disrupted(new(5,0,0),new(4,0,2)));
Check("no receiver behind the play", !FeedRules.Ahead(-2) && FeedRules.Ahead(-.5f));
Check("limit forecasting to one more reach beyond the skating estimate",
    FeedRules.WithinForecast(.5f,625,3) && FeedRules.WithinForecast(.875f,64,3) &&
    !FeedRules.WithinForecast(.88f,64,3) && FeedRules.WithinForecast(3f,.25f,3));
Check("do not credit a distant goalie clearance as a poke on a moving lane",
    !FeedRules.WithinForecast(1.804f,6.97f*6.97f,3));
Check("a teammate skating toward the feed stays in the lane",
    FeedRules.WithinForecast(1.227f,7.12f*7.12f,3,-6.9f) &&
    !FeedRules.WithinForecast(1.227f,7.12f*7.12f,3,6.9f));
Check("predict the point of closest approach with movement perpendicular to the puck",
    Math.Abs(FeedRules.ClosestTime(new(4,1,2),new(10,0,0),new(0,0,-5),0)-.4f)<.0001f);
Check("only count travel still ahead at loss of control",
    Math.Abs(FeedRules.ClosestTime(new(4,1,0),new(10,0,0),new(2,0,0),.2f)-.25f)<.0001f);
Check("bound pursuit and do not reverse time after crossing",
    FeedRules.ClosestTime(new(40,0,0),new(10,0,0),new(5,0,0),0)==.5f &&
    FeedRules.ClosestTime(new(4,0,0),new(10,0,0),new(10,0,0),0)==.5f &&
    FeedRules.ClosestTime(new(4,0,0),new(10,0,0),new(5,0,0),.5f)==0);
Check("exclude puckhandling taps and stale releases",
    !FeedRules.InFlight(.12,default,new(1,0,0),feedIn) &&
    !FeedRules.InFlight(6,default,new(10,0,0),feedIn) &&
    !FeedRules.InFlight(.5,default,new(3,0,0),new(.5f,0,0)));
Check("native pass attempt event signature",
    typeof(MatchStatistics).GetMethod("RecordPassAttempted",new[]{typeof(PlayerSnapshot)}) != null);

// 30 Hz replay samples immediately before contact.
Check("Elite 694 tick 15665, crease feed", !OnTarget(new(-.4998f,.135f,36.4435f), new(15.9901f,-.3686f,2.3974f)));
Check("3126 tick 9472, cross-crease", !OnTarget(new(-.0047f,.076f,37.6828f), new(-21.0255f,0,3.6102f)));
Check("3126 tick 30280, wide", !OnTarget(new(3.3219f,.076f,-38.4542f), new(-12.3559f,-.0004f,-19.5861f)));
Check("3125 tick 30143, goal-bound", OnTarget(new(-1.9264f,.1589f,36.7616f), new(10.0967f,5.2734f,21.6896f)));
Check("3125 still crossing at one second", !ScoringRules.StopConfirmed(1, false, false, true));
Check("shot over bar", !OnTarget(new(0,3,-39),new(0,1,-16)));
Check("behind goal", !OnTarget(new(0,0,41),new(0,0,20)));
Check("away", !OnTarget(new(0,0,38),new(0,0,-10)));
Check("centered shot", OnTarget(new(0,.1f,-35),new(0,0,-20)));
var flight = new ShotFlight();
Check("no flight survives a stray release", !flight.CanBlock(900));
flight.Start("CanadienGamer",1,1);
flight.Release("CranberryUser");
Check("3115 two sticks and 8.5 m/s during a carry do not make a block", !flight.CanBlock(8.5f*8.5f));
Check("fast shot stopped before the release callback remains eligible", flight.CanBlock(144));
flight.Release("CanadienGamer");
Check("a slow release remains eligible for a block before evidence of a check", flight.CanBlock(6.152f*6.152f));
flight.Start("CanadienGamer",1,2);
Check("a new touch by the same skater does not borrow the previous release", !flight.CanBlock(121));
flight.Reset();
Check("a new draw cannot borrow a release", !flight.CanBlock(400));
flight.Start("wing",1,9);
int attempts = 0;
for (int i=0; i<6; ++i)
    if (flight.TakeImpact(1,10,out _)) attempts++;
Check("six collider reports are one flight", attempts == 1);
flight.Start("wing",1,10);
Check("same physics step cannot rearm", !flight.TakeImpact(1,10,out _));
Check("live puck still dangerous", !ScoringRules.StopConfirmed(.4,false,true,false));
Check("deflected clear", ScoringRules.StopConfirmed(.25,false,false,false));
Check("quick rebound", ScoringRules.StopConfirmed(.03,true,false,false));
Check("Elite 680 goalie turns the puck away three frames before the horn",
    !ScoringRules.StopConfirmed(.1,false,false,true) && ScoringRules.StopConfirmed(.1,false,false,true,true));
Check("a horn alone is not proof that the goalie stopped the shot",
    !ScoringRules.StopConfirmed(.1,false,true,false,true) && !ScoringRules.StopConfirmed(0,false,false,false,true));
flight.Start("center",1,10.03);
Check("rebound shot belongs to center", flight.TakeImpact(1,10.09,out var id) && id=="center");
flight.Start("wing",1,11);
flight.Reset();
Check("phase reset", !flight.TakeImpact(1,12,out _));
Check("3126 draw row 3", !ScoringRules.CompletedPass(true,true,true,.86));
Check("3125 center to wing row 23", ScoringRules.CompletedPass(true,true,false,4.261));
Check("3125 wing back to defense row 25", ScoringRules.CompletedPass(true,true,false,1.51));
Check("3126 one-timer row 31", ScoringRules.CompletedPass(true,true,false,2.818));
Check("turnover", !ScoringRules.CompletedPass(false,true,false,1));
Check("stickhandling", !ScoringRules.CompletedPass(true,false,false,1));
Check("stale touch", !ScoringRules.CompletedPass(true,true,false,6));

Check("3126 draw 653 Red #22 wins", ScoringRules.DrawOutcome(PlayerTeam.Red,PlayerTeam.Red)=="successful");
Check("3126 Bucky loses the draw", ScoringRules.DrawOutcome(PlayerTeam.Blue,PlayerTeam.Red)=="failed");
Check("3115 period ends without control", ScoringRules.DrawOutcome(PlayerTeam.Blue,PlayerTeam.None)=="neutral");
Check("no phantom red draw", ScoringRules.DrawOutcome(PlayerTeam.Red,PlayerTeam.None)=="neutral");
Check("3125 center skating off line at tick 14409", !OnTarget(new(-10.7829f,.076f,34.2366f),new(3.5176f,0,8.1211f)));
Check("3115 post-block flight at tick 29816", !OnTarget(new(15.7391f,.105f,39.5395f),new(7.1701f,-.1249f,18.7178f)));
Check("3115 real impact a second before logged block", ScoringRules.Block(true,
    OnTarget(new(7.9689f,.2353f,17.4129f),new(-12.5035f,1.4211f,32.7278f)),
    OnTarget(new(7.9132f,.3376f,19.1095f),new(9.8373f,2.1109f,25.6808f))));
bool before = OnTarget(new(9.0243f,1.0672f,-23.9518f),new(-11.848f,.4587f,-19.8223f));
bool after = OnTarget(new(7.3f,1.3064f,-23.7834f),new(-27.5455f,3.664f,7.1476f));
Check("694 red RD turns shot back at tick 13621", ScoringRules.Block(true,before,after));
Check("shot through traffic", !ScoringRules.Block(true,true,true));
Check("not a block on a team pass", !ScoringRules.Block(false,true,false));
Check("not a block on a wide shot", !ScoringRules.Block(true,false,false));
Check("3125 redirect measured 7.85 m/s", ScoringRules.Directed(false,36,7.85f*7.85f));
Check("3126 live pass delta at 1289", ScoringRules.Directed(false,36,3.68f*3.68f));
Check("controlled soft feed", ScoringRules.Directed(true,.16f,.01f));
Check("no glancing release", !ScoringRules.Directed(false,50,.01f));
Check("no motion", !ScoringRules.Directed(true,0,5));
Check("one timer without hold", ScoringRules.Receive(false,true,1));
Check("stick graze is no reception", !ScoringRules.Receive(false,false,.03f));
Check("soft trap", ScoringRules.Receive(true,false,0));
Check("rapid relay", ScoringRules.Receive(false,false,5));
Check("give and go", ScoringRules.CompletedPass(true,true,false,.12));
Check("two sticks on one step cannot complete a zero-flight pass",
    !ScoringRules.CompletedPass(true,true,false,0) && ScoringRules.CompletedPass(true,true,false,.01));
Check("a fast rim stays eligible after contact with the wall",
    !FeedRules.Rebound(new(10,1,17),new(-2,0,16)));
Check("a hard end-board return needs prior feed evidence",
    FeedRules.Rebound(new(1,0,-28),new(1,0,6)) &&
    FeedRules.Rebound(new(20,0,2),new(-12,0,3)) &&
    FeedRules.Rebound(new(1,0,20),new(1,20,9)));
Check("both lines", ScoringRules.Crossing(true,-1,1)==(true,true));
Check("zone carry", ScoringRules.Crossing(true,0,1)==(false,true));
Check("same zone", ScoringRules.Crossing(true,1,1)==(false,false));
Check("retreat", ScoringRules.Crossing(true,1,-1)==(false,false));
Check("no cross-stoppage exit", ScoringRules.Crossing(false,-1,0)==(false,false));
Check("painted line is neutral both ways", ScoringRules.Zone(13.11f,PlayerTeam.Blue)==0 &&
      ScoringRules.Zone(-13.11f,PlayerTeam.Red)==0 && ScoringRules.Zone(-13.12f,PlayerTeam.Blue)==1);
Check("3126 Chitman releases beyond the line", ScoringRules.Crossing(true,ScoringRules.Zone(-8.2f,PlayerTeam.Blue),
      ScoringRules.Zone(-20,PlayerTeam.Blue))==(false,true));
Check("carry continues to the next tap", ScoringRules.ZoneLink(true,false,true,true,false,true));
Check("3126 qslvr recovers after losing control", !ScoringRules.ZoneLink(true,false,true,true,true,true));
Check("loose touch is not a carry", !ScoringRules.ZoneLink(true,false,true,false,false,true));
Check("confirmed feed may cross two lines", ScoringRules.ZoneLink(true,true,false,true,true,false));
Check("intervening opponent breaks continuity", !ScoringRules.ZoneLink(false,true,false,true,false,true));
Check("3137 Saint Walls backs inside while holding the same blade",
      ScoringRules.HeldZone(0,-14.78f,PlayerTeam.Red)==-1);
Check("3137 Saint Walls exits again on the same blade",
      ScoringRules.HeldZone(-1,-12.77f,PlayerTeam.Red)==0);
Check("3125 blurker reaches the line during the challenge",
      ScoringRules.HeldZone(0,13.15f,PlayerTeam.Red)==0);
Check("a small wobble cannot arm a second held exit",
      ScoringRules.HeldZone(0,-13.16f,PlayerTeam.Red)==0);
Check("same held line in the opposite direction",
      ScoringRules.HeldZone(0,-13.45f,PlayerTeam.Blue)==1 &&
      ScoringRules.HeldZone(1,-13.04f,PlayerTeam.Blue)==1 &&
      ScoringRules.HeldZone(1,-12.88f,PlayerTeam.Blue)==0);
Check("blue slot", ScoringRules.Slot(PlayerTeam.Blue,2,-35));
Check("blue own end", !ScoringRules.Slot(PlayerTeam.Blue,2,35));
Check("red slot", ScoringRules.Slot(PlayerTeam.Red,2,35));
Check("red own end", !ScoringRules.Slot(PlayerTeam.Red,2,-35));
Check("below goal line", !ScoringRules.Slot(PlayerTeam.Blue,0,-42));
Check("sharp angle", !ScoringRules.Slot(PlayerTeam.Red,8,38));
DuelTests.Run(Check);
if (args.Length == 2 && args[0] == "--duels") DuelTests.Replay(args[1], Check);
static double GoaliePoints(int saves,int allowed,bool final) =>
    ScoringRules.Rating(true,0,0,0,0,0,0,0,0,0,0,saves,allowed,false,false,final);
Check("no premature shutout", GoaliePoints(1,0,false)==10);
Check("shutout after buzzer", GoaliePoints(12,0,true)==220);
Check("no shutout without shots", GoaliePoints(0,0,true)==0);
Check("GA never earns save credit", GoaliePoints(12,1,true)==120);
Check("goal and GWG are distinct", ScoringRules.Rating(false,1,0,0,0,0,0,0,0,0,0,0,0,true,false,true)==105);
Check("same live weights", ScoringRules.Rating(false,1,1,2,3,1,1,1,1,2,1,0,0,true,true,false)==133);
var clock = new PlayClock();
clock.Observe(1,300,10);
clock.Observe(1,299,11);
Check("first touch halfway through tick", Math.Abs(clock.Read(11.5)-1.5f)<.001);
clock.Freeze(11.6);
Check("goal replay freezes clock", Math.Abs(clock.Read(20)-1.6f)<.001);
Check("last event before a goal retains its fraction", Math.Abs(clock.EventTime(20)-1.6f)<.001);
clock.Observe(1,299,25);
Check("faceoff resumes clock", Math.Abs(clock.Read(25.25)-1.85f)<.001);
Check("resumed faceoff does not collapse two stick contacts onto the same fraction",
    Math.Abs(clock.EventTime(25.25)-1.25f)<.001 && Math.Abs(clock.EventTime(25.64)-1.64f)<.001 &&
    Math.Abs(clock.EventTime(25.86)-1.86f)<.001);
clock.Observe(1,0,324);
Check("period ends at zero", clock.Read(325)==300);
Check("contacts after the display reaches zero retain time without lengthening regulation",
    Math.Abs(clock.EventTime(324.2)-300.2f)<.0001f && Math.Abs(clock.EventTime(324.6)-300.6f)<.0001f &&
    clock.Display(1,300.6f)==300 && clock.MatchLength(300.8f)==300);
clock.Freeze(324.990);
clock.Observe(2,300,330);
Check("second period offset", clock.Read(330)==300);
Check("a period cap never clips the next period", clock.EventTime(330)==300 &&
    Math.Abs(clock.Display(2,300.5f)-300.5f)<.0001f);
clock.Observe(3,300,645);
clock.Observe(3,110,835);
clock.Freeze(835.2);
Check("early finish stays early", Math.Abs(clock.Read(900)-790.2f)<.001);
clock.Reset();
clock.Observe(1,120,1000);
clock.Observe(1,0,1120);
clock.Observe(2,120,1130);
Check("custom period length", clock.Read(1130)==120);
clock.Observe(2,118,1132);
clock.Observe(2,119,1133);
Check("clock correction cannot reverse rows", clock.Read(1133)>=122);
Check("game hit hook signature", typeof(MatchStatistics).GetMethod("RecordHit",new[]{typeof(PlayerBody),typeof(PlayerBody)})!=null);
Check("physics hook signature", typeof(Puck).GetMethod("FixedUpdate",BindingFlags.Instance|BindingFlags.NonPublic)!=null);
ContactTests.Run(Check);
if (args.Length == 1 && args[0] == "--bench") ContactTests.Benchmark();
PossessionTests.Run(Check);
if (args.Length > 1 && args[0] == "--possession") {
    foreach (string path in args[1..]) PossessionTests.Replay(path);
    return;
}

var delayed = new[] {
    (1, 5.02f, 9, "rebound"),
    (1, 5.02f, 7, "save"), (1, 4.99f, 6, "shot"), (2, 300f, 11, "draw"),
    (1, 300f, 10, "horn"), (2, 300f, 12, "end")
};
var sortedRows = ExportOrder.Sort(delayed, e=>e.Item1, e=>e.Item2, e=>e.Item3, e=>e.Item4=="end");
Check("delayed save precedes tied rebound and cross-period draws stay ordered",
    string.Join(",", sortedRows.Select(e=>e.Item4)) == "shot,save,rebound,horn,draw,end");
Check("sort does not mutate live rows", delayed[0].Item4 == "rebound");
var raceClock = new PlayClock();
raceClock.Observe(1, 300, 1);
Check("frame to physics clock jitter never reverses time", raceClock.Read(1.8) == raceClock.Read(1.79));
raceClock.Reset();
Check("new game clock starts clean", raceClock.Read(1.0) == 0);

int nextCapture = 5;
int impact = ExportOrder.ReserveImpact(ref nextCapture);
int rebound = nextCapture++;
int lateShot = nextCapture++;
Check("missing touch on a same-clock save reserves shot, save, rebound in order",
    ExportOrder.BeforeImpact(lateShot, impact) == 5 && impact == 6 && rebound == 7);
Check("confirmed shot retains its earlier capture position", ExportOrder.BeforeImpact(3, impact) == 3);
BoardTests.Run();
GameStatsTests.Run();

var goalDraw = new[] {(1,326.15f,283), (1,326.67f,285), (2,326f,286), (2,326f,287)};
var afterGoal = ExportOrder.Timeline(goalDraw, x=>2, x=>x.Item2, x=>x.Item3, x=>false, x=>x.Item1).ToArray();
Check("3126 goal at 326.67 precedes the resumed draw at 326",
    afterGoal.Select(x=>x.Row.Item3).SequenceEqual(new[]{283,285,286,287}) && afterGoal.All(x=>x.Time==326f));
Check("only compressed contacts include the original time in the last field",
    string.Join("/",afterGoal.Select(x=>PlayClock.Original(x.Row.Item2,x.Time)))=="326.150/326.670//");
// Anonymized archive rows: game, period, elapsed, source order, end flag, draw.
if (args.Length == 2 && args[0] == "--order") {
    int count = 0, regressions = 0, games = 0;
    foreach (var group in System.IO.File.ReadLines(args[1]).Select(line => line.Split('\t')).GroupBy(r => r[0])) {
        var input = group.Select(r => (period:int.Parse(r[1]),
            time:float.Parse(r[2],System.Globalization.CultureInfo.InvariantCulture),
            order:int.Parse(r[3]), end:r[4]=="1", draw:r.Length>5 ? int.Parse(r[5]) : 0,
            expected:r.Length>6 ? float.Parse(r[6],System.Globalization.CultureInfo.InvariantCulture) : float.NaN)).ToArray();
        var result = ExportOrder.Timeline(input, x => x.period, x => x.time, x => x.order, x => x.end, x => x.draw).ToArray();
        if (input.Length != result.Length) throw new Exception("Lost an event");
        if (result.Any(x => !float.IsNaN(x.Row.expected) && Math.Abs(x.Time-x.Row.expected) > .001))
            throw new Exception("Server and website disagree on elapsed time for " + group.Key);
        for (int i=1;i<result.Length;i++) {
            if (input[i].time < input[i-1].time) regressions++;
            if (result[i].Time < result[i-1].Time) throw new Exception("Elapsed time reversed");
            if (result[i-1].Row.end && !result[i].Row.end) throw new Exception("Live event after end");
            if (!result[i].Row.end && result[i].Row.draw < result[i-1].Row.draw) throw new Exception("Event crossed a draw");
            if (result[i].Row.end == result[i-1].Row.end && result[i].Row.period == result[i-1].Row.period && result[i].Row.time == result[i-1].Row.time &&
                result[i].Row.order < result[i-1].Row.order) throw new Exception("Tie reversed");
        }
        count += result.Length;
        games++;
    }
    Console.WriteLine($"PASS  {count} events in {games} games, {regressions} elapsed regressions reduced to zero");
}

// Optional tab-separated game, row, tick, x, y, z, vx, vy, vz.
if (args.Length == 1 && args[0] != "--bench") {
    foreach (var line in System.IO.File.ReadLines(args[0])) {
        var fields = line.Split('\t');
        float Val(int i) => float.Parse(fields[i], System.Globalization.CultureInfo.InvariantCulture);
        bool target = OnTarget(new(Val(3), Val(4), Val(5)), new(Val(6), Val(7), Val(8)));
        Console.WriteLine($"{fields[0]}\t{fields[1]}\t{fields[2]}\t{target}");
    }
}
