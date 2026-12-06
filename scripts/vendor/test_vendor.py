import contextlib
import importlib.util
import io
import json
from pathlib import Path
import re
import subprocess
import tempfile
import unittest

spec = importlib.util.spec_from_file_location('vendor_tool', Path(__file__).with_name('vendor.py'))
v = importlib.util.module_from_spec(spec)
spec.loader.exec_module(v)

class VendorTests(unittest.TestCase):
    def test_initial_import_and_tamper(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp) / 'target'
            repo = Path(tmp) / 'source'
            repo.mkdir()
            (root / 'vendor').mkdir(parents=True)
            def g(*args):
                return subprocess.check_output(['git','-C',str(repo),*args]).decode().strip()
            g('init','-q')
            g('config','user.email','test@example.invalid')
            g('config','user.name','Fixture')
            (repo/'LICENSE').write_text('Fixture license\n')
            (repo/'nested').mkdir()
            (repo/'nested'/'x.txt').write_bytes(b'hello\r\n')
            (repo/'nested'/'run.sh').write_bytes(b'#!/bin/sh\n')
            (repo/'.gitattributes').write_text('*.txt -text\n')
            g('add','.')
            g('update-index','--chmod=+x','nested/run.sh')
            g('commit','-qm','fixture')
            sha, tree = g('rev-parse','HEAD'), g('rev-parse','HEAD^{tree}')
            source = dict(id='serenity',commit=sha,tree=tree,status='NOT_IMPORTED',license_status='CLEARED',required_notices=['LICENSE'])
            entries = v.inventory(repo,source)
            source.update(tracked_files=len(entries),tracked_bytes=sum(x['bytes'] for x in entries))
            lock = {'schema':1,'sources':[source,*[dict(source,id=i,license_status='PENDING_REVIEW') for i in ['serenity-docs','indotalent-whms']]]}
            v.save(root/'vendor/baselines.lock.json',lock)
            review = dict(source='serenity',commit=sha,tree=tree,reviewer='fixture',rights_evidence='fixture',entries=entries)
            with self.assertRaises(ValueError): v.import_source(root,lock,source,repo,review)
            for e in entries:
                if e['decision']=='pending': e.update(decision='include',reason='fixture')
            v.import_source(root,lock,source,repo,review)
            self.assertEqual((root/'vendor/serenity/nested/x.txt').read_bytes(),b'hello\r\n')
            v.verify(root,True)
            with self.assertRaises(ValueError): v.verify(root,False)
            (root/'vendor/serenity/nested/x.txt').write_text('tampered')
            with self.assertRaises(ValueError): v.verify(root,True)
            (root/'vendor/serenity/nested/x.txt').write_bytes(b'hello\r\n')

            def target_git(*args):
                return v.git(root, *args)

            target_git('init', '-q', '--template=')
            target_git('config', 'user.email', 'test@example.invalid')
            target_git('config', 'user.name', 'Fixture')
            target_git('config', 'core.autocrlf', 'true')
            (root/'.gitattributes').write_bytes(b'/vendor/serenity/** -text\n')
            target_git('add', '.')
            target_git('update-index', '--chmod=-x', 'vendor/serenity/nested/run.sh')
            target_git('commit', '-qm', 'wrong mode')
            with self.assertRaisesRegex(ValueError, 'Git tree mismatch'):
                v.verify(root, True, ref='HEAD')
            target_git('update-index', '--chmod=+x', 'vendor/serenity/nested/run.sh')
            target_git('commit', '-qm', 'preserve mode')
            v.verify(root, True, ref='HEAD')

            for row in lock['sources']:
                if row['id'] != 'serenity':
                    row.update(reference_mode='LOCAL_ONLY', license_status='BLOCKED', manifest=None)
            v.save(root/'vendor/baselines.lock.json', lock)
            (root/'.gitignore').write_bytes(b'/vendor/serenity-docs/\n/vendor/indotalent-whms/\n')
            target_git('add', '.gitignore', 'vendor/baselines.lock.json')
            target_git('commit', '-qm', 'approved local-only scope')
            valid = target_git('rev-parse', 'HEAD').decode().strip()
            v.verify(root, False, ref='HEAD')

            replacement = root/'replacement'
            for relative in ('vendor/baselines.lock.json', 'vendor/manifests/serenity.json',
                             '.gitignore', '.gitattributes'):
                for variant in ('missing', 'changed'):
                    with self.subTest(metadata=relative, variant=variant):
                        if variant == 'missing':
                            target_git('update-index', '--force-remove', '--', relative)
                        else:
                            replacement.write_bytes((root/relative).read_bytes() + b'\n')
                            blob = target_git('hash-object', '-w', str(replacement)).decode().strip()
                            target_git('update-index', '--cacheinfo', '100644,' + blob + ',' + relative)
                        bad_tree = target_git('write-tree').decode().strip()
                        bad = target_git('commit-tree', bad_tree, '-p', valid, '-m',
                                         'Invalid committed metadata').decode().strip()
                        if relative == 'vendor/manifests/serenity.json' and variant == 'missing':
                            missing_manifest = bad
                        target_git('read-tree', valid)
                        with self.assertRaisesRegex(ValueError, re.escape(relative)):
                            v.verify(root, False, ref=bad)

            target_git('read-tree', missing_manifest)
            target_git('update-ref', 'HEAD', missing_manifest)
            with self.assertRaisesRegex(ValueError, re.escape('vendor/manifests/serenity.json')):
                v.verify(root, False, ref='HEAD')
    def test_block_and_unsafe(self):
        for path in ['../x','a/../x','C:/x','a/.git/x','a/NUL.txt']:
            with self.assertRaises(ValueError): v.safe_path(path)
        with self.assertRaises(ValueError): v.validate_review({'id':'serenity-docs','license_status':'BLOCKED'}, {}, [])
        with self.assertRaisesRegex(ValueError, 'Local-only reference cannot be imported'):
            v.validate_review(dict(id='indotalent-whms', license_status='CLEARED',
                                   reference_mode='LOCAL_ONLY'), {}, [])

    def test_local_only_reference(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            v.git(root, 'init', '-q', '--template=')
            vendor = root / 'vendor'
            vendor.mkdir()
            docs = vendor / 'serenity-docs'
            docs.mkdir()
            v.git(docs, 'init', '-q', '--template=')
            v.git(docs, '-c', 'user.name=Fixture', '-c', 'user.email=test@example.invalid',
                  'commit', '--allow-empty', '-qm', 'pinned docs')
            pin, tree = v.git(docs, 'rev-parse', 'HEAD', 'HEAD^{tree}').decode().splitlines()
            base = dict(commit=pin, tree=tree, license_status='BLOCKED', status='NOT_IMPORTED', manifest=None)
            rows = [dict(base, id=source) for source in sorted(v.IDS)]
            next(row for row in rows if row['id'] == 'serenity-docs')['reference_mode'] = 'LOCAL_ONLY'
            v.save(vendor / 'baselines.lock.json', dict(schema=1, sources=rows))
            (root / '.gitignore').write_text('/vendor/serenity-docs/\n', encoding='utf-8')
            v.verify(root, True)

            docs.rename(vendor / 'parked-docs')
            v.verify(root, True)
            (vendor / 'parked-docs').rename(docs)

            info = root / '.git/info'
            info.mkdir(exist_ok=True)
            (info / 'exclude').write_bytes(b'/vendor/serenity-docs/\n')
            (root / '.gitignore').write_bytes(b'# No tracked vendor rule\n')
            v.git(root, 'add', '--', 'vendor/baselines.lock.json', '.gitignore')
            v.git(root, '-c', 'user.name=Fixture', '-c', 'user.email=test@example.invalid',
                  'commit', '-qm', 'local exclude only')
            with self.assertRaisesRegex(ValueError, 'tracked .gitignore'):
                v.verify(root, True, ref='HEAD')
            (root / '.gitignore').write_bytes(b'/vendor/serenity-docs/\n')

            manifest = vendor / 'manifests/serenity-docs.json'
            manifest.parent.mkdir()
            manifest.write_text('{}\n', encoding='utf-8')
            v.git(root, 'add', '--', str(manifest))
            v.git(root, 'add', '--', 'vendor/baselines.lock.json', '.gitignore')
            v.git(root, '-c', 'user.name=Fixture', '-c', 'user.email=test@example.invalid',
                  'commit', '-qm', 'committed local-only manifest')
            manifest_ref = v.git(root, 'rev-parse', 'HEAD').decode().strip()
            v.git(root, 'rm', '--', str(manifest))
            with self.assertRaisesRegex(ValueError, 'Local-only reference is tracked'):
                v.verify(root, True, ref=manifest_ref)

            v.git(root, 'update-index', '--add', '--cacheinfo', '160000,' + pin + ',vendor/serenity-docs')
            with self.assertRaisesRegex(ValueError, 'Local-only reference is tracked'):
                v.verify(root, True)

    def test_local_only_scope_requires_only_public_snapshot(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            v.git(root, 'init', '-q', '--template=')
            (root / 'vendor').mkdir()
            base = dict(commit='a' * 40, tree='b' * 40, license_status='BLOCKED',
                        status='NOT_IMPORTED', manifest=None)
            rows = [dict(base, id=source, reference_mode='LOCAL_ONLY') if source != 'serenity'
                    else dict(base, id=source) for source in sorted(v.IDS)]
            v.save(root / 'vendor/baselines.lock.json', dict(schema=1, sources=rows))
            (root / '.gitignore').write_text('/vendor/serenity-docs/\n/vendor/indotalent-whms/\n', encoding='utf-8')
            output = io.StringIO()
            with contextlib.redirect_stdout(output):
                v.verify(root, True)
            self.assertIn('indotalent-whms: local-only clone absent', output.getvalue())
            self.assertIn('INCOMPLETE: serenity\n', output.getvalue())

if __name__=='__main__': unittest.main()
