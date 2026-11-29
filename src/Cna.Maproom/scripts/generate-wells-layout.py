"""Project the committed invented scenario into the standalone map lab fixture."""
import json
import re
from pathlib import Path

root = Path(__file__).resolve().parents[1]
pack = json.loads((root.parent / "Cna.Core/Content/Fixtures/rules-lab.content.race-to-the-wells.v1.json").read_text())
assert pack["packId"] == "rules-lab.content.race-to-the-wells.v1"
assert all(source["kind"] == "repository-synthetic" for source in pack["sourceIndex"])

hexes = []
markers = []
for location in pack["locations"]:
    identifier = location["locationId"]
    col, row = map(int, re.fullmatch(r"c(\d+)-r(\d+)", identifier).groups())
    hexes.append(dict(id=identifier, col=col, row=row, terrain=location["terrainId"].split(".")[-1]))
    if location["origin"]["references"][0]["locator"].startswith("map.well."):
        markers.append(dict(hexId=identifier, kind="well", label=f"Well {len(markers) + 1}"))

hexsides = [
    dict(from_=edge["firstLocationId"], to=edge["secondLocationId"], kind=feature["featureId"].split(".")[-1])
    for edge in pack["edges"] for feature in edge["features"]
]
for edge in hexsides:
    edge["from"] = edge.pop("from_")

# One audience only; no opposing placements in the browser fixture.
own_ids = {element["elementId"] for element in pack["elements"] if element["sideId"] == "axis"}
units = [
    dict(id=p["elementId"], hexId=p["locationId"], side="axis", label=p["elementId"],
         strength=sum(c["currentToe"] for c in p["initialComponentToes"]))
    for p in pack["scenarios"][0]["initialPlacements"] if p["elementId"] in own_ids
]
layout = dict(version=1, hexes=hexes, hexsides=hexsides, markers=markers, units=units)
target = root / "projects/maproom-alpha/src/app/hex-map/race-to-the-wells.json"
target.write_text(json.dumps(layout, indent=2) + "\n")
