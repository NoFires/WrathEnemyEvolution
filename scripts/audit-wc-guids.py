#!/usr/bin/env python3
"""
Audits all vanilla BlueprintGuid constants referenced in VanillaGuids.cs against the
local WOTR 2.7.0x Bundles/blueprints-pack.bbp table of contents.
"""

from __future__ import annotations

import argparse
import json
import re
import struct
import sys
import uuid
import zipfile
from pathlib import Path

DEFAULT_BBP = Path(r"D:\SteamLibrary\steamapps\common\Pathfinder Second Adventure\Bundles\blueprints-pack.bbp")
GUID_CONST_RE = re.compile(r'public\s+const\s+string\s+(\w+)\s*=\s*"([^"]*)"\s*;')
ACTION_RE = re.compile(
    r's_Actions\[Tactic\.(\w+)\]\s*=\s*CreateAction\("([^"]+)",\s*VanillaGuids\.(\w+),(.*?)\);',
    re.DOTALL,
)

# The first GUID at a record offset is its serialized type, not its asset ID.
TYPE_IDS = {
    "Unit": {"fa4fa7e4548127a47a2846c91b051065"},
    "Template": {"c94b60b4c47e5f240acdbcc882e4db7a"},
    "Ability": {"da11db195c86e0d4dae17a2c03a4ba9a"},
    "Spell": {"da11db195c86e0d4dae17a2c03a4ba9a"},
    "Buff": {"618a7e0d54149064ab3ffa5d9057362c"},
    "Faction": {"9c187edec85a6b845a4998e7cf445685"},
    "Area": {"6181425e72507c148a67d77624419aec"},
    "Consideration": {
        "1007006aab66dc243945e2c588dfb73d", "8581d4f776ad6fb4e89a2e6db92951e5",
        "324c7612f08779b42ac10015576a2e34", "d3f60a19df016c743bee9602fe9fd091",
        "3ebd79916bb558a4db3cf9de29e71816", "cfa9165f375f25844aa88e396985c4ea",
        "c68acfc643fdfee48bae2a0caf87c6d2",
    },
}


def load_bbp_toc(bbp_path: Path) -> dict[str, int]:
    if not bbp_path.is_file():
        raise FileNotFoundError(f"blueprints-pack.bbp not found at: {bbp_path}")

    guids: dict[str, int] = {}
    with bbp_path.open("rb") as f:
        header = f.read(4)
        if len(header) != 4:
            raise ValueError("Invalid blueprints-pack.bbp header")
        (count,) = struct.unpack("<i", header)
        record_size = 20  # 16-byte raw GUID + uint32 offset
        if count <= 0 or count * record_size > bbp_path.stat().st_size - 4:
            raise ValueError("Invalid blueprint count")
        toc_bytes = f.read(count * record_size)
        if len(toc_bytes) != count * record_size:
            raise ValueError("Unexpected EOF reading blueprints-pack.bbp TOC")

        for raw_guid, offset in struct.iter_unpack("<16sI", toc_bytes):
            guids[uuid.UUID(bytes_le=raw_guid).hex] = offset

    return guids


def audit_actions(archive: Path, source: Path, constants: dict[str, str]) -> list[str]:
    text = source.read_text(encoding="utf-8")
    actions = ACTION_RE.findall(text)
    if not actions or len(actions) != text.count("= CreateAction("):
        return ["Unrecognized tactical action declarations"]
    if len({a[0] for a in actions}) != len(actions) or len({a[1] for a in actions}) != len(actions):
        return ["Duplicate tactic or action blueprint name"]

    needed = {constants.get(a[2]) for a in actions}
    abilities = {}
    with zipfile.ZipFile(archive) as records:
        for name in records.namelist():
            if not name.startswith(("Spells/", "Feats/VitalStrike/")) or not name.endswith(".jbp"):
                continue
            record = json.loads(records.read(name))
            if record["AssetId"] in needed:
                abilities[record["AssetId"]] = record["Data"]

    errors = []
    for tactic, _, key, options in actions:
        ability = abilities.get(constants.get(key))
        if not ability:
            errors.append(f"{tactic}: {key} missing from spell and feat data")
            continue
        if any(c["$type"].endswith(", AbilityVariants") for c in ability["Components"]):
            errors.append(f"{tactic}: choose a castable variant instead of a menu")
        if "swift: true" in options and "Quicken" not in ability["AvailableMetamagic"]:
            errors.append(f"{tactic}: Quicken not supported")
        if "self: true" in options:
            valid = ability["CanTargetSelf"]
        elif "targetFriend: true" in options:
            valid = ability["CanTargetFriends"]
        else:
            valid = ability["CanTargetEnemies"] or ability["CanTargetPoint"]
        if not valid:
            errors.append(f"{tactic}: incompatible native target flags")
    print(f"Audited tactical actions: {len(actions)} ({len(abilities)} distinct abilities)")
    return errors


def main() -> int:
    repo_root = Path(__file__).resolve().parent.parent
    default_source = repo_root / "src" / "WrathEnemyEvolution" / "Blueprints" / "VanillaGuids.cs"

    parser = argparse.ArgumentParser(description="Audit vanilla WOTR blueprint GUIDs against blueprints-pack.bbp")
    parser.add_argument("--bbp", type=Path, default=DEFAULT_BBP, help="Path to Bundles/blueprints-pack.bbp")
    parser.add_argument("--source", type=Path, default=default_source, help="Path to VanillaGuids.cs")
    parser.add_argument("--blueprints", type=Path, help="Optional game blueprints.zip with ability and target data")
    args = parser.parse_args()

    source_text = args.source.read_text(encoding="utf-8")
    matches = GUID_CONST_RE.findall(source_text)
    if not matches:
        print(f"ERROR: No GUID constants found in {args.source}", file=sys.stderr)
        return 1

    toc_guids = load_bbp_toc(args.bbp)
    errors = []
    with args.bbp.open("rb") as pack:
        for name, guid in matches:
            offset = toc_guids.get(guid.lower())
            if offset is None:
                errors.append(f"{name} missing or malformed: {guid}")
                continue
            pack.seek(offset)
            raw = pack.read(16)
            type_id = uuid.UUID(bytes_le=raw).hex if len(raw) == 16 else None
            valid = next((ids for prefix, ids in TYPE_IDS.items() if name.startswith(prefix)), set())
            if type_id not in valid:
                errors.append(f"{name} has unexpected type: {type_id}")

    if args.blueprints:
        errors.extend(audit_actions(args.blueprints, args.source.with_name("WorldCrawlPortedActions.cs"), dict(matches)))
    print(f"Total TOC GUIDs: {len(toc_guids)}")
    print(f"Audited GUIDs:   {len(matches)}")
    print(f"Invalid records: {len(errors)}")

    if errors:
        for error in errors:
            print(error, file=sys.stderr)
        return 1

    print("All referenced assets are present with expected blueprint types.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
