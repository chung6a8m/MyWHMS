#!/usr/bin/env python3
"""Inventory, import and verify reviewed Git-object snapshots (Python 3.10+)."""
import argparse
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import re
import shutil
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[2]
HEX40 = re.compile(r'[0-9a-f]{40}\Z')
IDS = {'serenity', 'serenity-docs', 'indotalent-whms'}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def load(path):
    return json.loads(path.read_text(encoding='utf-8'))


def save(path, data):
    tmp = path.with_name(path.name + '.tmp')
    tmp.write_text(json.dumps(data, ensure_ascii=False, indent=2) + '\n', encoding='utf-8', newline='\n')
    os.replace(tmp, path)


def git(repo, *args):
    return subprocess.check_output(['git', '-C', str(repo), *args])


def safe_path(path):
    p = PurePosixPath(path)
    require(not p.is_absolute() and str(p) == path and p.parts and
            all(x not in ('.', '..', '') and x.lower() != '.git' and
                not any(c in x for c in '\\:\x00<>|?*"') and not x.endswith((' ', '.'))
                and not re.fullmatch(r'(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\..*)?', x, re.I)
                for x in p.parts), 'Unsafe/nonportable path: ' + path)
    return p


def mandatory_exclusion(e):
    p = safe_path(e['path'])
    if e['mode'] not in ('100644', '100755'):
        return 'Non-regular Git entry (symlink/submodule)'
    if p.name.lower() in ('.gitattributes', '.gitmodules'):
        return 'Nested Git attributes/modules excluded to preserve byte integrity'
    if any(x.lower() in ('node_modules', 'bin', 'obj', '.vs', '__pycache__') for x in p.parts[:-1]):
        return 'Generated/runtime directory'
    if p.name.lower() == '.env' or p.suffix.lower() in ('.pfx', '.p12', '.key', '.pem', '.mdf', '.ldf', '.bak'):
        return 'Potential secret or database artifact'
    if e['path'].lower().startswith('presentation/aspnet/wwwroot/lib/syncfusion/'):
        return 'Syncfusion distribution not cleared'
    if e['bytes'] > 10_000_000:
        return 'Oversized tracked file; source-only import'
    return None


def inventory(repo, source):
    sha = source['commit']
    require(HEX40.fullmatch(sha), 'Invalid pinned commit')
    actual = git(repo, 'rev-parse', sha + '^{tree}').decode().strip()
    require(actual == source['tree'], 'Pinned tree mismatch')
    entries = []
    for line in git(repo, 'ls-tree', '-r', '-l', '-z', sha).split(b'\0'):
        if not line:
            continue
        meta, path = line.split(b'\t', 1)
        mode, kind, blob, size = meta.decode('ascii').split()
        e = dict(path=path.decode('utf-8'), mode=mode, blob=blob, bytes=int(size) if size != '-' else 0)
        safe_path(e['path'])
        reason = mandatory_exclusion(e)
        e.update(decision='exclude' if reason else 'pending', reason=reason or '')
        entries.append(e)
    return entries


def contract_bytes(root, path, tree):
    local = root / path
    if tree is None:
        return local.read_bytes()
    entries = git(root, 'ls-tree', '-z', tree, '--', path).split(b'\0')[:-1]
    require(len(entries) == 1 and entries[0].startswith((b'100644 blob ', b'100755 blob ')),
            'Ref must track a regular contract file: ' + path)
    blob = entries[0].split(b'\t', 1)[0].split()[2].decode('ascii')
    committed = git(root, 'cat-file', 'blob', blob)
    require(local.is_file() and not local.is_symlink(), 'Missing or non-regular checkout contract file: ' + path)
    # Repository metadata can be LF or CRLF in a normal checkout. Snapshot bytes are checked separately.
    require(local.read_bytes().replace(b'\r\n', b'\n') == committed.replace(b'\r\n', b'\n'),
            'Checkout contract differs from ref: ' + path)
    return committed


def sources(root, tree=None):
    lock = json.loads(contract_bytes(root, 'vendor/baselines.lock.json', tree).decode('utf-8'))
    require(lock['schema'] == 1, 'Unsupported lock schema')
    rows = lock['sources']
    require(len(rows) == len(IDS) and {s['id'] for s in rows} == IDS, 'Invalid source set')
    for s in rows:
        require(HEX40.fullmatch(s['commit']) and HEX40.fullmatch(s['tree']), 'Invalid pin')
    return lock, {s['id']: s for s in rows}


def ident(e):
    return (e['path'], e['mode'], e['blob'], e['bytes'])


def blob_hash(data):
    return hashlib.sha1(b'blob ' + str(len(data)).encode() + b'\0' + data).hexdigest()


def tree_hash(entries):
    root = {}
    for e in entries:
        parts = safe_path(e['path']).parts
        node = root
        for part in parts[:-1]:
            node = node.setdefault(part, {})
            require(isinstance(node, dict), 'Conflicting tree path')
        require(parts[-1] not in node and HEX40.fullmatch(e['blob']), 'Invalid tree entry')
        node[parts[-1]] = (e['mode'], e['blob'])

    def digest(node):
        data = b''
        for name, value in sorted(node.items(), key=lambda item: (item[0] + ('/' if isinstance(item[1], dict) else '')).encode('utf-8')):
            mode, sha = ('40000', digest(value)) if isinstance(value, dict) else value
            data += mode.encode('ascii') + b' ' + name.encode('utf-8') + b'\0' + bytes.fromhex(sha)
        return hashlib.sha1(b'tree ' + str(len(data)).encode() + b'\0' + data).hexdigest()
    return digest(root)


def validate_review(source, review, entries):
    require(source.get('reference_mode') != 'LOCAL_ONLY',
            'Local-only reference cannot be imported: ' + source['id'])
    require(source['license_status'] == 'CLEARED', 'Source not cleared for redistribution: ' + source['id'])
    require(review['source'] == source['id'] and review['commit'] == source['commit'] and
            review['tree'] == source['tree'], 'Review pin mismatch')
    require(review['reviewer'].strip() and review['rights_evidence'].strip(), 'Missing review attribution/evidence')
    reviewed = review['entries']
    require(tree_hash(reviewed) == source['tree'], 'Manifest does not reconstruct pinned Git tree')
    require([ident(e) for e in entries] == [ident(e) for e in reviewed], 'Review inventory differs from upstream')
    require(len({e['path'].casefold() for e in reviewed}) == len(reviewed), 'Case-colliding paths')
    for e in reviewed:
        require(e['decision'] in ('include', 'exclude') and e['reason'].strip(), 'Unreviewed entry: ' + e['path'])
        require(not mandatory_exclusion(e) or e['decision'] == 'exclude', 'Forbidden inclusion: ' + e['path'])
    included = {e['path'] for e in reviewed if e['decision'] == 'include'}
    require(included and set(source['required_notices']) <= included, 'Missing required notices or empty snapshot')
    return reviewed


def import_source(root, lock, source, repo, review):
    reviewed = validate_review(source, review, inventory(repo, source))
    require(len(reviewed) == source['tracked_files'] and sum(e['bytes'] for e in reviewed) == source['tracked_bytes'], 'Inventory totals mismatch')
    vendor = root / 'vendor'
    target = vendor / source['id']
    require(source['status'] == 'NOT_IMPORTED' and not target.exists(), 'Initial import only; do not overwrite snapshots')
    with tempfile.TemporaryDirectory(prefix='.vendor-stage-', dir=vendor) as temp:
        stage = Path(temp) / 'snapshot'
        stage.mkdir()
        for e in reviewed:
            if e['decision'] != 'include':
                continue
            data = git(repo, 'cat-file', 'blob', e['blob'])
            require(len(data) == e['bytes'] and blob_hash(data) == e['blob'], 'Git blob mismatch: ' + e['path'])
            require(not data.startswith(b'version https://git-lfs.github.com/spec/v1\n'), 'Unresolved LFS: ' + e['path'])
            p = stage.joinpath(*safe_path(e['path']).parts)
            p.parent.mkdir(parents=True, exist_ok=True)
            p.write_bytes(data)
            if e['mode'] == '100755':
                p.chmod(0o755)
            e['sha256'] = hashlib.sha256(data).hexdigest()
        manifest = vendor / 'manifests' / (source['id'] + '.json')
        require(not manifest.exists(), 'Manifest already exists')
        manifest.parent.mkdir(parents=True, exist_ok=True)
        stage.rename(target)
        try:
            save(manifest, review)
            source['status'] = 'IMPORTED'
            source['manifest'] = 'manifests/' + manifest.name
            source['included_files'] = sum(e['decision'] == 'include' for e in reviewed)
            source['excluded_files'] = len(reviewed) - source['included_files']
            source['included_bytes'] = sum(e['bytes'] for e in reviewed if e['decision'] == 'include')
            source['excluded_bytes'] = source['tracked_bytes'] - source['included_bytes']
            save(vendor / 'baselines.lock.json', lock)
        except Exception:
            shutil.rmtree(target)
            manifest.unlink(missing_ok=True)
            raise


def verify(root, allow_incomplete, ref=None):
    tree = git(root, 'rev-parse', '--verify', '--end-of-options', ref + '^{tree}').decode().strip() if ref else None
    _, rows = sources(root, tree)
    vendor = root / 'vendor'
    if tree:
        print('Committed verification against ' + ref + ' (tree ' + tree + ')')
        if any(s['status'] == 'IMPORTED' for s in rows.values()):
            contract_bytes(root, '.gitattributes', tree)
        if any(s.get('reference_mode') == 'LOCAL_ONLY' for s in rows.values()):
            contract_bytes(root, '.gitignore', tree)
    else:
        print('Worktree-only verification. Use --ref to check the committed vendor contract.')
    missing = []
    for s in rows.values():
        target = vendor / s['id']
        relative = 'vendor/' + s['id']
        prefix = relative + '/'
        if s.get('reference_mode') == 'LOCAL_ONLY':
            require(s['id'] in {'serenity-docs', 'indotalent-whms'} and
                    s['status'] == 'NOT_IMPORTED' and s['manifest'] is None,
                    'Invalid local-only reference status')
            manifest = 'vendor/manifests/' + s['id'] + '.json'
            tracked = git(root, 'ls-tree', '-r', '-z', tree, '--', relative, manifest) if tree else None
            require(not tracked and not git(root, 'ls-files', '-z', '--', relative, manifest)
                    and not (root / manifest).exists(), 'Local-only reference is tracked or has a manifest: ' + s['id'])
            ignored = subprocess.run(['git', '-C', str(root), 'check-ignore', '-v', '-z', '--stdin'],
                                     input=(prefix + '\0').encode('utf-8'), check=False, capture_output=True)
            require(ignored.returncode == 0, 'Git ignore rule missing for local-only reference: ' + s['id'])
            if tree:
                rule = ignored.stdout.split(b'\0')
                require(len(rule) == 5 and rule[0] == b'.gitignore' and rule[2] == ('/' + prefix).encode('utf-8'),
                        'Local-only reference must be ignored by the tracked .gitignore: ' + s['id'])
            if target.exists() or target.is_symlink():
                require(not target.is_symlink() and (target / '.git').is_dir(), 'Expected a standalone local-only clone')
                pin, pinned_tree = git(target, 'rev-parse', 'HEAD', 'HEAD^{tree}').decode().splitlines()
                require((pin, pinned_tree) == (s['commit'], s['tree']), 'Local-only reference pin mismatch')
                require(not git(target, 'status', '--porcelain=v1', '--untracked-files=all'),
                        'Local-only reference has working-tree changes')
                print(s['id'] + ': local-only clone matches pin')
            else:
                print(s['id'] + ': local-only clone absent (expected in a fresh MyWHMS checkout)')
            continue
        tracked = git(root, 'ls-tree', '-r', '-z', tree, '--', relative) if tree else None
        if s['status'] == 'NOT_IMPORTED':
            require(not tracked and not target.exists() and not (vendor / 'manifests' / (s['id'] + '.json')).exists(), 'Unexpected unregistered snapshot')
            missing.append(s['id'])
            continue
        require(s['status'] == 'IMPORTED' and s['license_status'] == 'CLEARED', 'Invalid import status')
        require(s['manifest'] == 'manifests/' + s['id'] + '.json', 'Invalid manifest path')
        review = json.loads(contract_bytes(root, 'vendor/' + s['manifest'], tree).decode('utf-8'))
        entries = review['entries']
        validate_review(s, review, entries)
        require(len(entries) == s['tracked_files'] and sum(e['bytes'] for e in entries) == s['tracked_bytes'], 'Inventory totals mismatch')
        included = [e for e in entries if e['decision'] == 'include']
        require(len(included) == s['included_files'] and len(entries)-len(included) == s['excluded_files'], 'Count mismatch')
        if 'included_bytes' in s or 'excluded_bytes' in s:
            included_bytes = sum(e['bytes'] for e in included)
            require(s['included_bytes'] == included_bytes and
                    s['excluded_bytes'] == s['tracked_bytes'] - included_bytes, 'Byte totals mismatch')
        if tracked is not None:
            expected = {
                f"{e['mode']} blob {e['blob']}\t{prefix}{e['path']}".encode('utf-8') for e in included
            }
            require(set(tracked.split(b'\0')[:-1]) == expected, 'Git tree mismatch (paths, blobs or modes): ' + s['id'])
        require(target.is_dir() and not target.is_symlink(), 'Missing snapshot directory')
        actual = set()
        for p in target.rglob('*'):
            require(not p.is_symlink(), 'Symlink in snapshot: ' + str(p))
            if p.is_file():
                actual.add(p.relative_to(target).as_posix())
        require(actual == {e['path'] for e in included}, 'Missing or extra files: ' + s['id'])
        for e in included:
            data = target.joinpath(*safe_path(e['path']).parts).read_bytes()
            require(len(data) == e['bytes'] and blob_hash(data) == e['blob'] and
                    hashlib.sha256(data).hexdigest() == e['sha256'], 'Content mismatch: ' + e['path'])
        print(s['id'] + ': verified ' + str(len(included)) + ' included files')
        if tree:
            print(s['id'] + ': verified committed paths, Git blobs and modes against ' + ref)
    if missing:
        print('INCOMPLETE: ' + ', '.join(missing))
        require(allow_incomplete, 'Required public snapshots are missing')
    else:
        print('Required snapshots and local-only references verified. Build exclusion requires separate evidence.')


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--root', type=Path, default=ROOT)
    sub = p.add_subparsers(dest='command', required=True)
    for name in ('inventory', 'import'):
        a = sub.add_parser(name)
        a.add_argument('source', choices=sorted(IDS))
        a.add_argument('--repo', type=Path, required=True)
        a.add_argument('--review', type=Path, required=True)
    v = sub.add_parser('verify')
    v.add_argument('--allow-incomplete', action='store_true')
    v.add_argument('--ref', help='Verify metadata policy, paths, Git blobs and modes in this committed tree')
    args = p.parse_args()
    try:
        root = args.root.resolve()
        lock, rows = sources(root)
        if args.command == 'verify':
            verify(root, args.allow_incomplete, args.ref)
        else:
            s = rows[args.source]
            if args.command == 'inventory':
                require(not args.review.exists(), 'Refusing to overwrite review')
                entries = inventory(args.repo, s)
                require(len(entries) == s['tracked_files'] and sum(e['bytes'] for e in entries) == s['tracked_bytes'], 'Inventory totals differ from lock')
                save(args.review, dict(source=s['id'], commit=s['commit'], tree=s['tree'], reviewer='', rights_evidence='', entries=entries))
                print('Review required: ' + str(len(entries)) + ' entries')
            else:
                import_source(root, lock, s, args.repo, load(args.review))
    except (ValueError, KeyError, OSError, subprocess.CalledProcessError) as e:
        p.exit(1, 'ERROR: ' + str(e) + '\n')


if __name__ == '__main__':
    main()
