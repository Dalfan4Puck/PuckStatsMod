"""Re-run the 2.07 regression set without Puck login, private replays or a database."""
import argparse
from collections import Counter, defaultdict
import csv
import hashlib
import json
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory
from zipfile import ZipFile
from compare_stats import report

ROOT = Path(__file__).resolve().parent
FIXTURES = ROOT / "Fixtures"
SHA256 = "15a47413f46d47999a52d063f2d2aae0d72ca4e0e6018a764511ccf7615ef21b"


def require(cond, message):
    if not cond:
        raise ValueError(message)


def run(command):
    ret = subprocess.run(command, cwd=ROOT, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                         text=True, encoding="utf8", errors="replace")
    if ret.returncode:
        sys.stderr.write(ret.stdout[-4000:])
        ret.check_returncode()
    return ret.stdout.splitlines()


def reader(path, header=True):
    with path.open(encoding="utf-8-sig", newline="") as f:
        yield from (csv.DictReader(f) if header else csv.reader(f))


def baseline(work, name, got):
    frozen = dict(reader(work / (name + ".csv"), False))
    mismatches = [k for k in sorted(frozen.keys() | got.keys()) if frozen.get(k) != got.get(k)]
    print(f"{name}    {len(got)} results, {len(mismatches)} changed from 2.07")
    for k in mismatches[:12]:
        print(f"  {k}    {frozen.get(k)} -> {got.get(k)}")
    return len(mismatches)


def human(work, got):
    counts = defaultdict(Counter)
    missed = []
    for case, event, label in reader(work / "review.csv", False):
        if label == "?":
            continue
        kind = event.rsplit("-", 1)[-1]
        ok = got.get(event) == label
        counts[kind][ok] += 1
        if not ok:
            missed.append(case)
    for name, s in sorted(counts.items()):
        print(f"{name}    {s[True]}/{sum(s.values())} agree with the locked visual read")
    print("Review disagreements    " + (", ".join(missed) or "none"))
    require(sum(sum(c.values()) for c in counts.values()) == 46, "Missing graded cases")


def clock_checks(path, site):
    files = defaultdict(list)
    previous, old, new = {}, 0, 0
    for row in reader(path):
        key = row["game"], row["draw"]
        if row["kind"] == "touch":
            if key in previous:
                old += int(row["old"] == previous[key]["old"])
                new += int(row["observed"] == previous[key]["observed"])
            previous[key] = row
        files[row["game"]].append(dict(id=int(row["order"]), period=row["period"], gameTime=row["ordered"],
            sourceGameTime=row["sourceGameTime"], name="faceoff" if row["kind"] == "start" else row["kind"],
            observed=float(row["observed"])))
    print(f"Different touch frames tied within a draw    {old} before, {new} now")
    require(len(files) == 25 and old == 89 and new == 0, "Frame timing regression")
    if not site:
        return
    sys.path.insert(0, str(site.resolve(strict=True)))
    import pbp_analytics as pbp
    worst = 0
    for game, rows in files.items():
        ordered = pbp.normalized(reversed(rows))
        require([r["id"] for r in rows] == [r["id"] for r in ordered], "Importer order " + game)
        t = [float(r["gameTime"]) for r in ordered]
        require(t == sorted(t), "Non-monotonic display clock " + game)
        worst = max(worst, max(abs(pbp.event_clock(r) - r["observed"]) for r in ordered))
    print(f"{pbp.VERSION}    {sum(map(len,files.values()))} rows round-tripped, max error {worst*1000:.3f} ms")
    require(worst <= .00055, "Clock round trip exceeded the expected rounding error")


def comparison_checks(work):
    ref = "20261213_040706"
    official = work / f"Test_{ref}_stats.json"
    companion = work / f"Test_{ref}_gamestats.json"
    box = dict(teamStats=dict(gameReferenceId=ref, modVersion="2.08"),
               players=[dict(steamId="01", faceoffWins=0, passes=3), dict(steamId="02", faceoffWins=1)])
    official.write_text(json.dumps(box))
    require(report(official)["status"] == "missing_puck", "Missing comparison treated as zero")
    game = dict(source="game", gameReferenceId=ref, modVersion="2.08", players=[
        dict(steamId="01", team="Blue", skater=dict(faceoffsWon=1, passesCompleted=1), goalie=dict(passesCompleted=1)),
        dict(steamId="01", team="Red", skater=dict(faceoffsWon=0, passesCompleted=1), goalie=dict(passesCompleted=0)),
        dict(steamId="02", team="Red", skater=dict(faceoffsWon=0))])
    companion.write_text(json.dumps(game))
    result = report(official)
    require(result["differences"] == [
        dict(steamId="01", metric="faceoffWins", puck=1, tooltip=0),
        dict(steamId="02", metric="faceoffWins", puck=0, tooltip=1)], "Missed attribution or double-counted roles")
    companion.write_text(json.dumps(dict(game, isSnapshot=True)))
    require(report(official)["status"] == "snapshot", "Scored manual snapshot")
    companion.write_text(json.dumps(dict(game, gameReferenceId="different")))
    try:
        report(official)
    except ValueError:
        print("PASS  comparison matches IDs, merges team switches and detects equal-total credit changes")
    else:
        raise ValueError("Cross-game comparison")


def verify(work, site):
    comparison_checks(work)
    package = FIXTURES / "review-2.07.zip"
    require(hashlib.sha256(package.read_bytes()).hexdigest() == SHA256, "Wrong or incomplete review pack")
    with ZipFile(package) as archive:
        for name in archive.namelist():
            require(Path(name).name == name and name.endswith((".tsv", ".csv")), "Invalid fixture")
            (work / name).write_bytes(archive.read(name))
    run(["dotnet", "build", "ReplayScoring.csproj", "-c", "Release", "--nologo"])
    dll = ROOT / "bin/Release/net9.0/ReplayScoring.dll"

    def test(kind, *files):
        lines = run(["dotnet", dll, "--" + kind, *files])
        if kind == "bench":
            print(f"Unit tests    {sum(s.startswith('PASS') for s in lines)} checks")
        elif kind == "duels":
            n = sum(s.startswith("WIN ") for s in lines)
            print(f"Puck battles    {n} decided")
            require(n == 25, "Duel results changed")
        for line in lines:
            if (line.startswith(("REPLAY ", "CLOCK ", "FLIGHT ", "REVIEW ")) or
                    (line.startswith("GRIP ") and "trials" in line) or "regressions reduced" in line):
                print(line)
    test("bench")
    archived = sorted(FIXTURES.glob("*.tsv"))
    require(len(archived) >= 5, "Missing control replays")
    test("possession", *archived)
    test("duels", work / "duels.tsv")
    test("order", work / "full-order.tsv")
    test("flight", work / "flight-audit.tsv")
    test("clocks", work / "clock-input.tsv", work / "clocks.csv")
    clock_checks(work / "clocks.csv", site)
    test("grip", work / "grip.tsv", work / "grip.csv")
    test("review", work / "decisions.tsv", work / "model.csv")
    grip = {r["id"]: r["first"] for r in reader(work / "grip.csv")}
    got = {r["id"]: r["decision"] for r in reader(work / "model.csv")}
    changes = baseline(work, "grip-baseline", grip) + baseline(work, "baseline", got)
    human(work, got)
    require(changes == 0, "Review the changed decisions before accepting a new baseline")
    print("PASS    No scoring regression against the frozen sample")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--site", type=Path, help="Optional directory with pbp_analytics.py")
    options = parser.parse_args()
    with TemporaryDirectory(prefix="phl-stats-") as temp:
        verify(Path(temp), options.site)
