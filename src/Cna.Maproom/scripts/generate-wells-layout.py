"""Generate Maproom development fixtures from the repository's invented Wells packs."""
import hashlib
import json
import re
from pathlib import Path

root = Path(__file__).resolve().parents[1]
fixtures = root.parent / "Cna.Core/Content/Fixtures"
output = root / "projects/maproom-alpha/src/app/hex-map"


def project_geography(version):
    pack_id = f"rules-lab.content.race-to-the-wells.v{version}"
    pack = json.loads((fixtures / f"{pack_id}.json").read_text())
    assert pack["packId"] == pack_id
    assert all(source["kind"] == "repository-synthetic" for source in pack["sourceIndex"])
    hexes, markers = [], []
    for location in pack["locations"]:
        identifier = location["locationId"]
        col, row = map(int, re.fullmatch(r"c(\d+)-r(\d+)", identifier).groups())
        hexes.append(dict(id=identifier, col=col, row=row, terrain=location["terrainId"].split(".")[-1]))
        if location["origin"]["references"][0]["locator"].startswith("map.well."):
            markers.append(dict(hexId=identifier, kind="well", label=f"Well {len(markers) + 1}"))
    hexsides = [
        {"to": edge["secondLocationId"], "kind": feature["featureId"].split(".")[-1], "from": edge["firstLocationId"]}
        for edge in pack["edges"] for feature in edge["features"]
    ]
    return pack, dict(hexes=hexes, hexsides=hexsides, markers=markers)


# Preserve the standalone v1 lab's single synthetic seat.
pack, geography = project_geography(1)
own_ids = {element["elementId"] for element in pack["elements"] if element["sideId"] == "axis"}
units = [
    dict(id=p["elementId"], hexId=p["locationId"], side="axis", label=p["elementId"],
         strength=sum(c["currentToe"] for c in p["initialComponentToes"]))
    for p in pack["scenarios"][0]["initialPlacements"] if p["elementId"] in own_ids
]
(output / "race-to-the-wells.json").write_text(json.dumps(dict(version=1, **geography, units=units), indent=2) + "\n")

# The hot-seat fixture is public static geography only. Placements belong to the observation.
_, geography = project_geography(2)
static = dict(gridOrientation="pointy-odd-row-one-based", **geography)
digest = hashlib.sha256(json.dumps(static, sort_keys=True, separators=(",", ":")).encode()).hexdigest()
(output / "wells-v2.development.json").write_text(json.dumps(dict(layoutHash=digest, **static), indent=2) + "\n")
