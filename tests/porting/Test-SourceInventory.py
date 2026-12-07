"""Compare the published metadata inventory with the pinned local Git objects."""

import argparse
import json
from pathlib import Path
import re
import subprocess


ROOT = Path(__file__).resolve().parents[2]
REFERENCE = ROOT / 'vendor' / 'indotalent-whms'
REGISTER = ROOT / 'docs' / 'porting' / 'INDOTALENT_SOURCE.tsv'
API = 'Presentation/ASPNET/BackEnd/Controllers/'
PAGES = 'Presentation/ASPNET/FrontEnd/Pages/'
FEATURES = 'Core/Application/Features/'
VERBS = re.compile(r'^[ \t]*\[Http(\w+)\("([\w/{}:.?-]+)"\)\]', re.M)
TEST_ATTRIBUTE = re.compile(r'^[ \t]*\[(TestCase|Test)\b', re.M)
TEST = re.compile(
    r'((?:^[ \t]*\[(?:TestCase|Test)\b[^\n]*\]\s*)+)'
    r'public\s+(?:async\s+)?(?:Task|void)\s+(\w+)\s*\(', re.M)


def git(*arguments, input_bytes=None):
    return subprocess.run(['git', '-C', str(REFERENCE), *arguments], input=input_bytes,
                          check=True, capture_output=True).stdout


def load_files(pin, paths):
    requests = ''.join(f'{pin}:{path}\n' for path in paths).encode()
    objects = git('cat-file', '--batch', input_bytes=requests)
    position = 0
    for path in paths:
        end = objects.index(b'\n', position)
        _, kind, length = objects[position:end].split()
        assert kind == b'blob', path
        position = end + 1
        end = position + int(length)
        yield path, objects[position:end].decode('utf-8-sig').replace('\r\n', '\n')
        position = end + 1
    assert position == len(objects)


def inventory(pin):
    paths = set(git('ls-tree', '-r', '--name-only', pin).decode().splitlines())
    inspected = sorted(path for path in paths if
                       (path.startswith(API) and path.endswith('.cs')) or
                       (path.startswith(PAGES) and path.endswith('.cshtml')) or
                       (path.startswith('Tests/') and path.endswith('.cs')))
    for path, source in load_files(pin, inspected):
        file = Path(path)
        if path.startswith(API):
            controller = file.stem.removesuffix('Controller')
            assert '[Route("api/[controller]")]' in source, path
            verbs = list(VERBS.finditer(source))
            assert len(verbs) == len(re.findall(r'\[Http[A-Z]\w*\b', source)), path
            for match in verbs:
                verb, template = match.groups()
                declarations = source[match.end():].split('{', 1)[0]
                action = re.search(r'\b(\w+)\s*\(', declarations).group(1)
                yield 'API', path, f'{verb.upper()} /api/{controller}/{template}', action
        elif path.startswith(PAGES):
            page = re.search(r'^@page(?:\s+"([^"\n]*)")?\s*$', source, re.M)
            if page:
                route = '/' + path.removeprefix(PAGES).removesuffix('.cshtml')
                if page.group(1):
                    template = page.group(1)
                    route = template if template.startswith('/') else f'{route}/{template}'
                if route.endswith('/Index'):
                    route += ' (also ' + route.removesuffix('Index') + ')'
                companion = path + '.js'
                yield 'PAGE', path, route, companion if companion in paths else '-'
        else:
            tests = list(TEST.finditer(source))
            assert sum(len(TEST_ATTRIBUTE.findall(test[1])) for test in tests) == len(
                TEST_ATTRIBUTE.findall(source)), path
            for match in tests:
                attributes, method = match.groups()
                cases = TEST_ATTRIBUTE.findall(attributes)
                yield 'TEST', path, method, f'{len(cases)} NUnit case(s)'

    for path in paths:
        file = Path(path)
        if not path.endswith('.cs'):
            continue
        if path.startswith('Core/Domain/Entities/'):
            yield 'ENTITY', path, file.stem, '-'
        elif path.startswith('Core/Domain/Enums/'):
            yield 'ENUM', path, file.stem, '-'
        elif path.startswith(FEATURES):
            manager = path.removeprefix(FEATURES).split('/')[0]
            yield 'FEATURE', path, file.stem, manager
        elif path.startswith('Infrastructure/Infrastructure/DataAccessManager/EFCore/'):
            yield 'PERSISTENCE', path, file.stem, '-'
        elif path.startswith('Infrastructure/Infrastructure/SecurityManager/'):
            yield 'IDENTITY', path, file.stem, '-'
        elif path.startswith('Infrastructure/Infrastructure/SeedManager/'):
            yield 'SEED', path, file.stem, '-'


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--write', action='store_true', help='Regenerate the metadata inventory')
    arguments = parser.parse_args()
    # Keep this mapping tied to the reviewed revision even after a future vendor refresh.
    pin = '10d2fb5782cc1a371040a88f02de265c455dd643'
    assert git('rev-parse', 'HEAD').decode().strip() == pin, 'Unexpected local reference HEAD'
    rows = sorted(inventory(pin))
    assert len(rows) == len(set(rows)), 'Duplicate inventory rows'
    rows_text = 'kind\tsource_path\tsymbol_or_route\trelated\n' + ''.join(
        '\t'.join(row) + '\n' for row in rows)
    if arguments.write:
        REGISTER.write_text(rows_text, encoding='utf-8', newline='\n')
    if not REGISTER.exists() or REGISTER.read_text(encoding='utf-8') != rows_text:
        raise SystemExit('01A-MAP-01 FAIL: committed inventory differs from the pinned Git objects')
    totals = {kind: sum(row[0] == kind for row in rows) for kind in sorted({row[0] for row in rows})}
    print(json.dumps({'test': '01A-MAP-01', 'source': pin, 'actual': totals, 'result': 'PASS'}))


if __name__ == '__main__':
    main()
