import importlib.util
import json
from pathlib import Path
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
    def test_block_and_unsafe(self):
        for path in ['../x','a/../x','C:/x','a/.git/x','a/NUL.txt']:
            with self.assertRaises(ValueError): v.safe_path(path)
        with self.assertRaises(ValueError): v.validate_review({'id':'serenity-docs','license_status':'BLOCKED'}, {}, [])

if __name__=='__main__': unittest.main()
