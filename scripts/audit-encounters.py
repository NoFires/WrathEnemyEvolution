#!/usr/bin/env python3
"""Read-only WOTR 2.7 scene reference audit. Requires Python lz4. A reference does not prove a spawn."""

import argparse
import mmap
import re
import runpy
import struct
import sys
import uuid
from collections import defaultdict
from pathlib import Path

try:
    import lz4.block
except ImportError:
    sys.exit("This optional audit needs a Python environment with lz4.block.")

GUIDS = runpy.run_path(str(Path(__file__).with_name("audit-wc-guids.py")))
SOURCE = Path(__file__).resolve().parents[1] / "src" / "WrathEnemyEvolution"
AREA = uuid.UUID(next(iter(GUIDS["TYPE_IDS"]["Area"]))).bytes_le
UNIT = uuid.UUID(next(iter(GUIDS["TYPE_IDS"]["Unit"]))).bytes_le
PART = uuid.UUID("60192bc8449d2d944a99c6c58f48814b").bytes_le
MECHANICS = uuid.UUID("c542bb267f6d4651af99d4c5b3a0df9a").bytes_le


def read_catalogs():
    def source(file):
        return re.sub(r"//.*", "", (SOURCE / file).read_text(encoding="utf-8"))

    constants = dict(GUIDS["GUID_CONST_RE"].findall(source("Blueprints/VanillaGuids.cs")))
    catalog = source("Core/EliteEncounterCatalog.cs")
    pairs = re.findall(r"^\s*Add\(\s*(Area\w+),\s*(Unit\w+),", catalog, re.M)
    if not pairs or len(pairs) != len(re.findall(r"^\s*Add\(", catalog, re.M)):
        raise ValueError("Unrecognized elite catalog entries")
    elites = [(constants[a], u) for a, u in pairs]
    if len({(a, constants[u]) for a, u in elites}) != len(elites):
        raise ValueError("Duplicate elite area and unit GUID pair")

    registry = source("Blueprints/IconicEncounterRegistry.cs")
    bosses = defaultdict(list)
    for unit, boss in re.findall(r"AddBoss\(VanillaGuids\.(\w+),\s*BossId\.(\w+)", registry):
        bosses[boss].append(unit)
    rules = source("Core/BossCatalog.cs")
    locations = {}
    for cases, rule in re.findall(r"((?:case BossId\.\w+:\s*)+)return ([^;]+);", rules):
        for boss in re.findall(r"case BossId\.(\w+):", cases):
            locations[boss] = re.findall(r'areaName == "([^"]+)"', rule)
    if (not bosses or bosses.keys() != locations.keys() or not all(locations.values())
            or sum(map(len, bosses.values())) != len(re.findall(r"^\s*AddBoss\(", registry, re.M))):
        raise ValueError("Unrecognized boss registration or area rules")
    return constants, elites, bosses, locations


def scene_index(bbp, units):
    toc = GUIDS["load_bbp_toc"](bbp)
    names, parts, scenes = {}, defaultdict(list), defaultdict(set)
    with bbp.open("rb") as pack, mmap.mmap(pack.fileno(), 0, access=mmap.ACCESS_READ) as data:
        for key, guid in units.items():
            offset = toc.get(guid)
            if offset is None or data[offset:offset + 16] != UNIT:
                raise ValueError(f"{key} is missing or not a BlueprintUnit ({guid})")
        offsets = sorted(toc.values()) + [len(data)]
        for start, end in zip(offsets, offsets[1:]):
            kind = data[start:start + 16]
            if kind not in (AREA, PART, MECHANICS):
                continue
            record = data[start:end]
            guid = uuid.UUID(bytes_le=record[-16:]).hex
            if toc.get(guid) != start:
                raise ValueError(f"Invalid blueprint record at offset {start}")
            if kind == AREA:
                # The serialized asset name precedes the trailing GUID.
                match = re.search(rb"\x0eIsMayMapWindow..(\w+)$", record[:-16], re.S)
                if match:
                    names[match[1].decode()] = guid
                index = record.index(b"\x07m_Parts") + 8
                count, = struct.unpack_from("<I", record, index)
                for raw, in struct.iter_unpack("<16s", record[index + 4:index + 4 + count * 16]):
                    parts[guid].append(uuid.UUID(bytes_le=raw).hex)
            if kind == MECHANICS:
                # Additional encounter scenes identify their owning area explicitly.
                match = re.search(rb"\x04Area(.{16})\x05Scene\x0bm_SceneName", record, re.S)
                if not match:
                    continue
                guid = uuid.UUID(bytes_le=match[1]).hex
                pos = match.end()
            else:
                field = b"m_DynamicScene\x0bm_SceneName"
                pos = record.index(field) + len(field)
            scene = record[pos + 1:pos + 1 + record[pos]].decode().lower()
            if scene:
                scenes[guid].add(scene + ".scenes")
    for area, children in parts.items():
        for child in children:
            scenes[area].update(scenes[child])
    return names, scenes


def unpack_scene(path):
    data = path.read_bytes()
    if not data.startswith(b"UnityFS\0\0\0\0\x08"):
        raise ValueError(f"Unsupported UnityFS header in {path}")
    header = data.index(b"\0", data.index(b"\0", 12) + 1) + 1
    size, packed, full, flags = struct.unpack_from(">QIII", data, header)
    if size != len(data) or flags != 0x243:
        raise ValueError(f"Unexpected scene size or flags in {path}")
    pos = (header + 20 + 15) & ~15
    info = lz4.block.decompress(data[pos:pos + packed], uncompressed_size=full)
    pos = (pos + packed + 15) & ~15
    count, = struct.unpack_from(">I", info, 16)
    result = bytearray()
    for full, packed, codec in struct.iter_unpack(">IIH", info[20:20 + 10 * count]):
        block = data[pos:pos + packed]
        if codec in (2, 3):
            block = lz4.block.decompress(block, uncompressed_size=full)
        if codec not in (0, 2, 3) or len(block) != full:
            raise ValueError(f"Unsupported UnityFS block in {path}")
        result.extend(block)
        pos += packed
    return result


def audit(bbp, verbose):
    constants, elites, bosses, locations = read_catalogs()
    keys = {unit for _, unit in elites}.union(*bosses.values())
    units = {key: constants[key] for key in keys}
    names, scenes = scene_index(bbp, units)
    areas = {guid: name for name, guid in names.items()}
    for area, unit in elites:
        if area not in areas:
            raise ValueError(f"{unit} refers to a missing or unrecognized BlueprintArea ({area})")
    checks = [(areas[a], u, [u]) for a, u in elites]
    checks.extend((area, boss, variants) for boss, variants in bosses.items() for area in locations[boss])
    targets = defaultdict(set)
    for area, _, variants in checks:
        targets[area].update(variants)

    found = {}
    for area, variants in targets.items():
        for file in sorted(scenes[names[area]]):
            data = unpack_scene(bbp.parent / file)
            for key in variants:
                if b"\x20\0\0\0" + units[key].encode() in data:
                    found.setdefault((area, key), file)

    failures = missing_elites = missing_bosses = 0
    unseen = set().union(*bosses.values())
    for area, label, variants in checks:
        hits = [u for u in variants if (area, u) in found]
        if hits:
            if label in bosses:
                unseen.difference_update(hits)
            if verbose:
                for key in hits:
                    role = f"{label} / " if label != key else ""
                    print(f"{area} / {role}{key}  {units[key]}  {found[area, key]}")
            continue
        if label in bosses:
            missing_bosses += 1
        else:
            missing_elites += 1
        if (area == "DrezenCitadel_Level2" and label == "UnitChorussinaMinibossLucky"
                and units[label] == "201d1050ed29db94f86413a2d497310e"):
            print(f"Blueprint only (compatibility variant)  {area} / {label}  {units[label]}")
        else:
            print(f"Missing scene reference  {area} / {label}", file=sys.stderr)
            failures += 1
    total = len(checks) - len(elites)
    print(f"Elite pairs  {len(elites) - missing_elites}/{len(elites)} in {len(set(a for a, _ in elites))} areas")
    print(f"Boss area rules  {total - missing_bosses}/{total} for {len(bosses)} bosses (any registered variant)")
    if unseen:
        print("Boss variants without direct scene references  " + ", ".join(sorted(unseen)))
    return int(failures > 0)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--bbp", type=Path, default=GUIDS["DEFAULT_BBP"], help="blueprints-pack.bbp beside *.scenes")
    parser.add_argument("--verbose", action="store_true", help="Show first matching scene for each unit")
    args = parser.parse_args()
    try:
        sys.exit(audit(args.bbp, args.verbose))
    except (OSError, ValueError, KeyError, struct.error, lz4.block.LZ4BlockError) as exc:
        sys.exit(f"Encounter audit failed: {exc}")
