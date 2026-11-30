"""Deterministic generator for original Race to the Wells synthetic content."""
import argparse
import json
from dataclasses import dataclass, replace
from pathlib import Path
from hashlib import sha256

SOURCE = "sandtable-race-to-the-wells"
PACK_ID = "rules-lab.content.race-to-the-wells.v1"
SCENARIO_ID = "race-to-the-wells"
V2_PACK_ID = "rules-lab.content.race-to-the-wells.v2"
V2_SCENARIO_ID = "race-to-the-wells-v2"
CONTACT_LAB_PACK_ID = "rules-lab.content.race-to-the-wells.contact-lab.v1"
CONTACT_LAB_SCENARIO_ID = "race-to-the-wells-contact-lab"
OUTPUT = Path(__file__).resolve().parents[2] / "src/Cna.Core/Content/Fixtures" / f"{PACK_ID}.json"


def location_id(column: int, row: int) -> str:
    return f"c{column:02d}-r{row:02d}"


def origin(locator: str) -> dict:
    return {"kind": "synthetic", "references": [{"sourceId": SOURCE, "locator": locator}]}


@dataclass(frozen=True)
class ScenarioConfig:
    columns: int = 12
    rows: int = 15
    seed: int = 20261129
    pass_columns: tuple[int, ...] = (2, 6, 10)
    start_zone_depth: int = 3
    start_zone_clear_pairs: int = 26
    clear_pairs: int = 42
    elements_per_side: int = 14
    stronger_count: int = 4
    foot_cp: int = 3
    standard_rating: int = 1
    stronger_rating: int = 2
    infantry_toe: int = 10
    basic_morale: int = 0
    initial_ammunition: int = 10
    end_turn: int = 3
    end_stage: int = 3
    pack_id: str = PACK_ID
    scenario_id: str = SCENARIO_ID
    approach_tracks: bool = True

    @property
    def ledge_row(self) -> int:
        return (self.rows + 1) // 2

    @property
    def wells(self) -> tuple[str, ...]:
        return tuple(location_id(column, self.ledge_row) for column in self.pass_columns)


V2_CONFIG = ScenarioConfig(rows=13, clear_pairs=26, foot_cp=10, stronger_count=0, stronger_rating=1,
                           pack_id=V2_PACK_ID, scenario_id=V2_SCENARIO_ID, approach_tracks=False)


def build_map(config: ScenarioConfig) -> tuple[list[dict], list[dict], list[dict]]:
    """Generate a reflected odd-row offset grid, with no duplicate edges."""
    if config.rows % 2 != 1 or config.start_zone_depth >= config.ledge_row - 2:
        raise ValueError("Grid needs an odd row count and space between start zones and Ledge")
    if len(set(config.pass_columns)) != 3 or not all(1 <= c <= config.columns for c in config.pass_columns):
        raise ValueError("Exactly three distinct pass columns must lie on the grid")

    def rank(cell: tuple[int, int]) -> bytes:
        return sha256(f"{config.seed}:{cell[0]}:{cell[1]}".encode("ascii")).digest()

    north_cells = [(c, r) for c in range(1, config.columns + 1) for r in range(1, config.ledge_row)]
    start = sorted((cell for cell in north_cells if cell[1] <= config.start_zone_depth), key=rank)
    middle = sorted((cell for cell in north_cells if cell[1] > config.start_zone_depth), key=rank)
    middle_clear = config.clear_pairs - config.start_zone_clear_pairs
    if not 0 <= config.start_zone_clear_pairs <= len(start) or not 0 <= middle_clear <= len(middle):
        raise ValueError("Clear terrain target exceeds available mirrored cells")
    clear = set(start[:config.start_zone_clear_pairs] + middle[:middle_clear])
    locations, weather, edges = [], [], []
    for c in range(1, config.columns + 1):
        for r in range(1, config.rows + 1):
            identifier = location_id(c, r)
            reflected_row = min(r, config.rows + 1 - r)
            location_kind = ("well" if identifier in config.wells else
                             "start.north" if r <= config.start_zone_depth else
                             "start.south" if r > config.rows - config.start_zone_depth else "location")
            location_origin = origin(f"map.{location_kind}.{identifier}")
            locations.append({"locationId": identifier, "kind": "hex",
                              "terrainId": "land.terrain.clear" if (c, reflected_row) in clear else "land.terrain.desert",
                              "sourceCoordinate": None, "origin": location_origin})
            weather.append({"locationId": identifier, "weatherArea": "a" if r <= config.ledge_row else "b",
                            "origin": origin(f"map.weather.{identifier}")})
            # Each row contains horizontal neighbours. Adjacent rows contain vertical
            # and offset diagonal neighbours; odd row parity is preserved by reflection.
            candidates = [(c + 1, r), (c, r + 1), (c + (1 if r % 2 else -1), r + 1)]
            for nc, nr in candidates:
                if not 1 <= nc <= config.columns or not 1 <= nr <= config.rows:
                    continue
                other = location_id(nc, nr)
                first, second = sorted((identifier, other))
                locator = f"map.edge.{first}.{second}"
                feature = None
                if r != nr and config.ledge_row in (r, nr):
                    # Diagonal connections must also have a ridge; otherwise they
                    # introduce unintended unmarked crossings adjacent to a pass.
                    feature = "track" if c == nc and c in config.pass_columns else "ridge"
                elif config.approach_tracks and c == nc and c in config.pass_columns and (r, nr) in (
                        (config.ledge_row - 2, config.ledge_row - 1),
                        (config.ledge_row + 1, config.ledge_row + 2)):
                    feature = "track"
                elif r == nr and reflected_row == 1 and c == 1:
                    feature = "road"
                features = [] if feature is None else [{"featureId": f"land.edge.{feature}",
                                                        "directionFromLocationId": None,
                                                        "origin": origin(f"{locator}.{feature}")}]
                edges.append({"firstLocationId": first, "secondLocationId": second,
                              "features": features, "origin": origin(locator)})
    edges.sort(key=lambda edge: (edge["firstLocationId"], edge["secondLocationId"]))
    return locations, weather, edges


def build_pack(config: ScenarioConfig) -> dict:
    locations, weather, edges = build_map(config)
    if not 1 <= config.elements_per_side <= min(20, config.columns * config.start_zone_depth):
        raise ValueError("Elements per side must be between 1 and 20 and fit the start zone")
    if not 0 <= config.stronger_count <= config.elements_per_side:
        raise ValueError("Stronger count must fit roster")
    if min(config.foot_cp, config.infantry_toe, config.standard_rating, config.stronger_rating) < 1:
        raise ValueError("Infantry profiles require positive allowance, TOE and rating")
    # Start closest counters on pass columns; fill baseline and remaining start
    # cells in evenly spaced column order. South uses identical reflected positions.
    starts = [(column, config.start_zone_depth) for column in config.pass_columns]
    columns = list(range(1, config.columns + 1, 2)) + list(range(2, config.columns + 1, 2))
    starts += [(column, row) for row in range(1, config.start_zone_depth + 1)
               for column in columns if (column, row) not in starts]
    formations, elements, placements = [], [], []
    organization = "land.organization.battalion"
    for prefix, side in (("north", "axis"), ("south", "commonwealth")):
        for index, (column, row) in enumerate(starts[:config.elements_per_side], 1):
            identifier = f"{prefix}-rifle-{index:02d}"
            formation, component = identifier + ".formation", identifier + ".toe"
            rating = config.stronger_rating if index <= config.stronger_count else config.standard_rating
            formations.append({"formationId": formation, "sideId": side, "parentFormationId": None,
                               "organizationId": organization, "origin": origin(formation)})
            elements.append({"elementId": identifier, "sideId": side, "parentFormationId": formation,
                             "organizationId": organization, "mobilityId": "land.mobility.non-motorized",
                             "baseCapabilityPointAllowance": config.foot_cp, "placementMode": "independent",
                             "combatClassificationId": "land.combat-classification.combat-unit",
                             "combatOrigin": origin(identifier + ".combat"),
                             "components": [{"componentId": component,
                                             "componentClassId": "land.combat-component.infantry",
                                             "maximumToe": config.infantry_toe,
                                             "defensiveCloseAssaultRating": rating,
                                             "origin": origin(component)}],
                             "breakdownVehicleCohort": None, "origin": origin(identifier)})
            placement_row = row if prefix == "north" else config.rows + 1 - row
            placements.append({"elementId": identifier, "locationId": location_id(column, placement_row),
                               "initialComponentToes": [{"componentId": component, "currentToe": config.infantry_toe,
                                                         "origin": origin(identifier + ".initial-toe")}],
                               "origin": origin(identifier + ".placement")})
    return {"schemaVersion": 6, "formatId": "sandtable.content-json.v5", "packId": config.pack_id,
            "rulesetId": "cna-1979.1",
            "capabilities": ["land.combat-components", "land.element-mobility", "land.formations",
                             "land.hex-topology", "land.initial-deployment", "land.weather-areas"],
            "capabilityProfileId": "sandtable.capability.breakdown-truck-battalion.v1",
            "sourceIndex": [{"sourceId": SOURCE, "kind": "repository-synthetic"}],
            "locations": locations, "weatherAreaAssignments": weather, "edges": edges,
            "formations": formations, "elements": elements,
            "scenarios": [{"scenarioId": config.scenario_id, "start": {"gameTurn": 1, "operationStage": 1},
                           "end": {"gameTurn": config.end_turn, "operationStage": config.end_stage},
                           "initialPlacements": placements, "origin": origin(config.scenario_id)}]}


def contact_lab_pack(config: ScenarioConfig) -> dict:
    pack = build_pack(config)
    pack["packId"] = CONTACT_LAB_PACK_ID
    scenario = pack["scenarios"][0]
    scenario["scenarioId"] = CONTACT_LAB_SCENARIO_ID
    moved = {f"{side}-rifle-{index:02}": location_id(column, row)
             for side, row in (("north", config.ledge_row - 1), ("south", config.ledge_row))
             for index, column in enumerate(sorted(config.pass_columns), 1)}
    for placement in scenario["initialPlacements"]:
        if placement["elementId"] in moved:
            placement["locationId"] = moved[placement["elementId"]]
            placement["origin"] = origin(placement["elementId"] + ".contact-lab-placement")
    # Only the adjacent test counters use the existing certified force-assignment
    # profile. The original scenario has lower allowances and mixed ratings.
    for element in pack["elements"]:
        if element["elementId"] in moved:
            element["baseCapabilityPointAllowance"] = 10
            element["components"][0]["defensiveCloseAssaultRating"] = 1
    return pack


def canonical_bytes(config: ScenarioConfig, contact_lab: bool = False) -> bytes:
    pack = contact_lab_pack(config) if contact_lab else build_pack(config)
    return json.dumps(pack, separators=(",", ":"), ensure_ascii=True).encode("ascii")



def companion_bytes(config: ScenarioConfig, contact_lab: bool = False) -> dict[str, bytes]:
    pack = contact_lab_pack(config) if contact_lab else build_pack(config)
    binding = {"contractVersion": 1, "contentPackId": pack["packId"],
               "contentHash": f"sha256:{sha256(canonical_bytes(config, contact_lab)).hexdigest()}"}

    def fact(id_key: str, identifier: str, value_key: str, value: int, label: str) -> dict:
        return {id_key: identifier, value_key: value, "sourceId": SOURCE,
                "locator": f"combat.{label}.{identifier}"}

    combat = binding | {
        "formationMorale": [fact("formationId", f["formationId"], "basicMorale", config.basic_morale, "morale")
                            for f in pack["formations"]],
        "componentRatings": [fact("componentId", c["componentId"], "offensiveCloseAssaultRating",
                                  c["defensiveCloseAssaultRating"], "offensive")
                             for e in pack["elements"] for c in e["components"]],
        "elementAmmunition": [fact("elementId", e["elementId"], "initialPoints", config.initial_ammunition, "ammunition")
                             for e in pack["elements"]],
    }
    center_pass = sorted(config.pass_columns)[1]
    retreat = binding | {"anchors": [
        {"sideId": side, "locationId": location_id(center_pass, row), "kind": "friendly-supply-direction",
         "sourceId": SOURCE, "locator": f"retreat.{side}"}
        for side, row in (("axis", 1), ("commonwealth", config.rows))]}
    return {suffix: json.dumps(value, separators=(",", ":"), ensure_ascii=True).encode("ascii")
            for suffix, value in (("combat-source-v1", combat), ("retreat-source-v1", retreat))}

def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path)
    variant = parser.add_mutually_exclusive_group()
    variant.add_argument("--contact-lab", action="store_true", help="Generate the adjacent-counter variant")
    variant.add_argument("--v2", action="store_true", help="Generate the separately versioned scenario")
    parser.add_argument("--elements-per-side", type=int)
    parser.add_argument("--rows", type=int)
    parser.add_argument("--start-zone-depth", type=int)
    parser.add_argument("--clear-pairs", type=int)
    parser.add_argument("--start-zone-clear-pairs", type=int)
    parser.add_argument("--check", action="store_true", help="Compare instead of overwriting")
    args = parser.parse_args()
    config = replace(V2_CONFIG if args.v2 else ScenarioConfig(), **{
        key: getattr(args, key) for key in ("elements_per_side", "rows", "start_zone_depth",
                                            "clear_pairs", "start_zone_clear_pairs")
        if getattr(args, key) is not None})
    output = args.output or OUTPUT.with_name(f"{CONTACT_LAB_PACK_ID if args.contact_lab else config.pack_id}.json")
    artifacts = {output: canonical_bytes(config, args.contact_lab)}
    artifacts.update({output.with_name(f"{output.stem}.{suffix}.json"): content
                      for suffix, content in companion_bytes(config, args.contact_lab).items()})
    for path, data in artifacts.items():
        if args.check:
            if path.read_bytes() != data:
                parser.error(f"Generated bytes differ from {path}")
        else:
            path.write_bytes(data)
        print(f"{path}: {len(data)} bytes, sha256:{sha256(data).hexdigest()}")


if __name__ == "__main__":
    main()
