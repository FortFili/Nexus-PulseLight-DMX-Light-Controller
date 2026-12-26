"""Build-time checks called as files, avoiding PowerShell 5.1 quoting issues."""
import argparse
import struct
import sys
from pathlib import Path


def main():
    p = argparse.ArgumentParser()
    p.add_argument('action', choices=('python', 'keys', 'runtime', 'qt-tests'))
    p.add_argument('paths', nargs='*')
    args = p.parse_args()
    if args.action == 'python':
        if sys.version_info[:2] != (3, 12) or struct.calcsize('P') != 8:
            raise SystemExit('Python 3.12 x64 richiesto')
        print(sys.executable)
        return
    if args.action == 'keys':
        sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
        from nexus.config import read_keys
        read_keys(args.paths[0])
        print('Abbinamento valido')
        return
    if args.action == 'runtime':
        import PySide6, numpy, pyaudiowpatch, zeroconf, cryptography, sounddevice
        from PySide6.QtWidgets import QApplication
        from PySide6.QtTest import QTest
        app = QApplication.instance() or QApplication([])
        print('Runtime e Qt OK:', PySide6.__version__)
        return
    if args.action == 'qt-tests':
        import unittest
        root, tests = map(lambda x: Path(x).resolve(), args.paths)
        sys.path.insert(0, str(root))
        from PySide6.QtWidgets import QApplication
        app = QApplication.instance() or QApplication([])
        suite = unittest.TestSuite()
        for pattern in ('test_ui.py', 'test_fog_preview.py', 'test_director_queue.py'):
            suite.addTests(unittest.defaultTestLoader.discover(str(tests), pattern=pattern))
        result = unittest.TextTestRunner(verbosity=2).run(suite)
        if not result.wasSuccessful() or result.skipped or result.testsRun < 12:
            raise SystemExit('Test Qt mancanti, saltati o falliti')


if __name__ == '__main__':
    main()
