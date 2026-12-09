"""Verify a closeout receipt table against the original immutable laptop ZIP."""

import argparse
import collections
import hashlib
import io
import json
from pathlib import Path
import re
import zipfile


def sha256(content):
    return hashlib.sha256(content).hexdigest()


def read_receipt_table(closeout):
    lines = iter(closeout.read_text(encoding="utf-8").splitlines())
    header = "| Receipt | Archive path | SHA-256 |"
    for line in lines:
        if line == header:
            break
    else:
        raise ValueError("Missing closeout receipt table")
    if next(lines, "") != "|---|---|---|":
        raise ValueError("Invalid closeout receipt table separator")
    rows = []
    for line in lines:
        if not line.startswith("|"):
            break
        match = re.fullmatch(r"\| ([^|]+) \| `([^`|]+)` \| `([a-f0-9]{64})` \|", line)
        if not match:
            raise ValueError(f"Invalid closeout receipt row: {line}")
        rows.append(match.groups())
    return rows


def reconcile(archive, closeout, expected_archive_sha256, expected_entries, expected_receipts):
    result = {
        "archivePath": str(archive.resolve()),
        "closeoutPath": str(closeout.resolve()),
        "expectedArchiveSha256": expected_archive_sha256.lower(),
        "archiveSha256": None,
        "crcPassed": False,
        "manifestExpected": expected_entries,
        "manifestEntries": 0,
        "manifestMatches": 0,
        "receiptsExpected": expected_receipts,
        "receiptsMatched": 0,
        "receipts": [],
        "errors": [],
        "status": "FAIL",
    }
    errors = result["errors"]
    try:
        archive_bytes = archive.read_bytes()
        result["archiveSha256"] = sha256(archive_bytes)
        if result["archiveSha256"] != result["expectedArchiveSha256"]:
            errors.append("Original archive SHA-256 mismatch")
        with zipfile.ZipFile(io.BytesIO(archive_bytes)) as source:
            names = source.namelist()
            name_counts = collections.Counter(name.casefold() for name in names)
            if len(name_counts) != len(names):
                errors.append("Duplicate or ambiguous ZIP entry")
            bad_crc = source.testzip()
            result["crcPassed"] = bad_crc is None
            if bad_crc is not None:
                errors.append(f"ZIP CRC mismatch: {bad_crc}")

            manifest = {}
            for line in source.read("SHA256SUMS").decode("utf-8").splitlines():
                match = re.fullmatch(r"([a-f0-9]{64})  (.+)", line)
                if not match:
                    raise ValueError(f"Invalid SHA256SUMS entry: {line}")
                digest, name = match.groups()
                if name in manifest:
                    errors.append(f"Duplicate SHA256SUMS entry: {name}")
                manifest[name] = digest
            result["manifestEntries"] = len(manifest)
            if len(manifest) != expected_entries or set(manifest) != set(names) - {"SHA256SUMS"}:
                errors.append("ZIP inventory differs from the expected manifest scope")
            observed = {}
            for name, digest in manifest.items():
                if name in names and name_counts[name.casefold()] == 1:
                    observed[name] = sha256(source.read(name))
                if observed.get(name) == digest:
                    result["manifestMatches"] += 1
                else:
                    errors.append(f"Missing, ambiguous or altered manifest entry: {name}")

            rows = read_receipt_table(closeout)
            labels = collections.Counter(label.casefold() for label, _, _ in rows)
            paths = collections.Counter(path.casefold() for _, path, _ in rows)
            if len(rows) != expected_receipts:
                errors.append("Unexpected closeout receipt count")
            for label, path, documented in rows:
                computed = observed.get(path)
                if labels[label.casefold()] != 1 or paths[path.casefold()] != 1 or name_counts[path.casefold()] > 1:
                    status = "AMBIGUOUS"
                elif computed is None:
                    status = "MISSING"
                elif computed != manifest[path]:
                    status = "ALTERED"
                elif computed != documented:
                    status = "HASH_MISMATCH"
                else:
                    status = "MATCH"
                    result["receiptsMatched"] += 1
                result["receipts"].append({
                    "receipt": label, "path": path, "documentedSha256": documented,
                    "computedSha256": computed, "status": status,
                })
                if status != "MATCH":
                    errors.append(f"{status}: {path}")
    except (OSError, ValueError, KeyError, zipfile.BadZipFile) as exc:
        errors.append(str(exc))
    if not errors:
        result["status"] = "PASS"
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", type=Path, required=True)
    parser.add_argument("--closeout", type=Path, required=True)
    parser.add_argument("--archive-sha256", required=True)
    parser.add_argument("--entries", type=int, default=917)
    parser.add_argument("--receipts", type=int, default=10)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    result = reconcile(args.archive, args.closeout, args.archive_sha256, args.entries, args.receipts)
    with args.output.open("x", encoding="utf-8") as output:
        json.dump(result, output, indent=2)
        output.write("\n")
    print(f"{result['status']}: {result['manifestMatches']}/{args.entries} manifest entries, "
          f"{result['receiptsMatched']}/{args.receipts} closeout receipts")
    return int(result["status"] != "PASS")


if __name__ == "__main__":
    raise SystemExit(main())
