"""Compare local Puck and Tooltip exports. Write one JSON line per game, with no network access."""
import argparse
import json
import re
import sys
from collections import defaultdict
from pathlib import Path


# Position-specific stats live on one role. All other totals combine both roles.
FIELDS = {
    "goals": ("totalGoals",), "assists": ("totalAssists",), "sog": ("totalShotsOnGoal",),
    "passes": ("passesCompleted", "both"), "passAttempts": ("passesAttempted", "both"),
    "shotAttempts": ("shotAttempts", "both"), "hits": ("hits", "both"),
    "takeaways": ("takeaways", "both"), "turnovers": ("giveaways", "both"),
    "blocks": ("blockedShots", "skater"), "faceoffWins": ("faceoffsWon", "skater"),
    "faceoffLosses": ("faceoffsLost", "skater"), "saves": ("saves", "goalie"),
    "goalsAllowed": ("goalsAgainst", "goalie"),
}


def native_count(row, field, role=None):
    if role is None:
        return row[field]
    if role == "both":
        return row["skater"][field] + row["goalie"][field]
    return row[role][field]


def compare(box, game, reference):
    team = box["teamStats"]
    if game["source"] != "game" or game["gameReferenceId"] != reference:
        raise ValueError("Puck game reference mismatch")
    # Archived Tooltip files before 2.07 carry their reference only in the filename.
    if team.get("gameReferenceId", reference) != reference:
        raise ValueError("Tooltip game reference mismatch")
    if "modVersion" in game and (game["modVersion"] != team.get("modVersion")
                                 or team.get("gameReferenceId") != reference):
        raise ValueError("Different or incomplete export versions")
    if game.get("isSnapshot"):
        return {"status": "snapshot"}
    if not game["players"] or not box["players"]:
        raise ValueError("Empty roster")
    rows = defaultdict(list)
    for row in game["players"]:
        rows[row["steamId"]].append(row)
    official = {row["steamId"]: row for row in box["players"]}
    if len(official) != len(box["players"]):
        raise ValueError("Duplicate Tooltip player")
    differences = []
    for player in sorted(official.keys() & rows.keys()):
        line = official[player]
        for metric, spec in FIELDS.items():
            if metric not in line:  # Earlier versions and role-specific fields
                continue
            puck = sum(native_count(row, *spec) for row in rows[player])
            if line[metric] != puck:
                differences.append(dict(steamId=player, metric=metric, puck=puck, tooltip=line[metric]))
    return dict(status="review" if differences or official.keys() != rows.keys() else "match",
                gameReferenceId=reference, modVersion=team.get("modVersion"), forfeit=game.get("forfeit"),
                onlyPuck=sorted(rows.keys()-official.keys()), onlyTooltip=sorted(official.keys()-rows.keys()),
                differences=differences)


def report(path):
    prefix = path.name.removesuffix("_stats.json")
    match = re.search(r"(\d{8}_\d{6})$", prefix)
    if not match or not path.name.endswith("_stats.json"):
        raise ValueError("Expected a timestamped Tooltip _stats.json file")
    game = path.with_name(prefix + "_gamestats.json")
    if not game.exists():
        return {"status": "missing_puck"}
    return compare(json.loads(path.read_bytes()), json.loads(game.read_bytes()), match[1])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("path", type=Path, help="Export folder or individual _stats.json")
    parser.add_argument("--replays", type=Path, help="Optional JSON map from full file prefix to PHL replay hash")
    args = parser.parse_args()
    links = json.loads(args.replays.read_bytes()) if args.replays else {}
    paths = sorted(args.path.rglob("*_stats.json")) if args.path.is_dir() else [args.path]
    if not paths:
        parser.error("No Tooltip exports found")
    failed = False
    for path in paths:
        try:
            result = report(path)
            replay = links.get(path.name.removesuffix("_stats.json"))
            if result["status"] == "review" and replay and re.fullmatch("[a-fA-F0-9]{64}", replay):
                result["replay"] = "https://phlstats.com/replay/?nointro&replayId=" + replay
        except (ValueError, KeyError, TypeError, OSError) as exc:
            result = dict(status="invalid", error=str(exc))
            failed = True
        print(json.dumps(dict(file=str(path), **result)))
    return int(failed)


if __name__ == "__main__":
    sys.exit(main())
