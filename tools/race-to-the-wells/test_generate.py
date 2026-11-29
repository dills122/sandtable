import unittest
from collections import Counter
from generate import build_map, build_pack, canonical_bytes, companion_bytes, CONTACT_LAB_PACK_ID, OUTPUT, ScenarioConfig, location_id


class MapTests(unittest.TestCase):
    def test_default_geometry(self):
        config = ScenarioConfig()
        locations, weather, edges = build_map(config)
        self.assertEqual(180, len(locations))
        self.assertEqual(180, len(weather))
        self.assertEqual({"land.terrain.clear": 84, "land.terrain.desert": 96},
                         Counter(location["terrainId"] for location in locations))
        self.assertEqual(len(edges), len({(edge["firstLocationId"], edge["secondLocationId"])
                                         for edge in edges}))
        self.assertEqual(3, len(config.wells))
        terrain = {location["locationId"]: location["terrainId"] for location in locations}
        edge_features = {(edge["firstLocationId"], edge["secondLocationId"]):
                         tuple(feature["featureId"] for feature in edge["features"]) for edge in edges}

        def mirror(identifier):
            column, row = identifier.split("-")
            return location_id(int(column[1:]), config.rows + 1 - int(row[1:]))

        for identifier, terrain_id in terrain.items():
            self.assertEqual(terrain_id, terrain[mirror(identifier)])
        for (first, second), features in edge_features.items():
            self.assertEqual(features, edge_features[tuple(sorted((mirror(first), mirror(second))))])
            first_row, second_row = int(first[-2:]), int(second[-2:])
            if abs(first_row - second_row) == 1 and config.ledge_row in (first_row, second_row):
                pass_edge = first[:3] == second[:3] and int(first[1:3]) in config.pass_columns
                self.assertEqual(("land.edge.track",) if pass_edge else ("land.edge.ridge",), features)

    def test_default_map_is_reproducible(self):
        self.assertEqual(build_map(ScenarioConfig()), build_map(ScenarioConfig()))
        self.assertEqual(OUTPUT.read_bytes(), canonical_bytes(ScenarioConfig()))

    def test_contact_lab_fixtures_are_reproducible(self):
        config = ScenarioConfig()
        path = OUTPUT.with_name(f"{CONTACT_LAB_PACK_ID}.json")
        self.assertEqual(path.read_bytes(), canonical_bytes(config, contact_lab=True))
        for suffix, data in companion_bytes(config, contact_lab=True).items():
            self.assertEqual(path.with_name(f"{path.stem}.{suffix}.json").read_bytes(), data)

    def test_v2_fixtures_are_reproducible_and_distinct(self):
        from generate import V2_CONFIG, V2_PACK_ID
        path = OUTPUT.with_name(f"{V2_PACK_ID}.json")
        pack = build_pack(V2_CONFIG)
        self.assertEqual(V2_PACK_ID, pack["packId"])
        self.assertEqual(28, len(pack["elements"]))
        self.assertEqual({10}, {element["baseCapabilityPointAllowance"] for element in pack["elements"]})
        self.assertEqual({1}, {component["defensiveCloseAssaultRating"] for element in pack["elements"] for component in element["components"]})
        self.assertEqual(path.read_bytes(), canonical_bytes(V2_CONFIG))
        for suffix, data in companion_bytes(V2_CONFIG).items():
            self.assertEqual(path.with_name(f"{path.stem}.{suffix}.json").read_bytes(), data)

    def test_roster_is_symmetric_and_configurable(self):
        for count in (14, 20):
            config = ScenarioConfig(elements_per_side=count)
            pack = build_pack(config)
            elements = pack["elements"]
            placements = pack["scenarios"][0]["initialPlacements"]
            self.assertEqual(2 * count, len(elements))
            self.assertEqual(2 * count, len({p["locationId"] for p in placements}))
            self.assertEqual({"land.mobility.non-motorized"}, {e["mobilityId"] for e in elements})
            self.assertTrue(all(e["breakdownVehicleCohort"] is None for e in elements))
            for north, south in zip(placements[:count], placements[count:]):
                self.assertEqual(north["locationId"][:3], south["locationId"][:3])
                self.assertEqual(config.rows + 1, int(north["locationId"][-2:]) + int(south["locationId"][-2:]))


if __name__ == "__main__":
    unittest.main()
