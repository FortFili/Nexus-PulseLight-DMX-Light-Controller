"""Simulated native WASAPI API: rejects overlapping lifetime and checks cleanup."""
import threading
import time
import types
import unittest
from concurrent.futures import ThreadPoolExecutor
from unittest.mock import patch
from nexus import audio

class AudioLifecycle(unittest.TestCase):
    def setUp(self):
        self.count=0;self.peak=0;self.starts=0;self.fail=False
        parent=self
        class Native:
            def __init__(self):
                parent.count+=1;parent.starts+=1;parent.peak=max(parent.peak,parent.count)
                if parent.count!=1: raise AssertionError('overlapping native instances')
                time.sleep(.005)
            def get_device_count(self):return 1
            def get_device_info_by_index(self,i):return dict(name='test',maxInputChannels=2,hostApi=0,defaultSampleRate=48000,isLoopbackDevice=True)
            def get_host_api_info_by_index(self,i):return {'name':'WASAPI'}
            def get_default_wasapi_loopback(self):return {'index':0}
            def get_default_input_device_info(self):return {'index':0}
            def open(self,**kw):
                if parent.fail:raise OSError('simulated open failure')
                return types.SimpleNamespace(stop_stream=lambda:None,close=lambda:None)
            def terminate(self):parent.count-=1
        self.module=types.SimpleNamespace(PyAudio=Native,paFloat32=1,paContinue=0)
        self.platform=patch.object(audio.sys,'platform','win32');self.platform.start();self.addCleanup(self.platform.stop)
        self.modules=patch.dict(audio.sys.modules,{'pyaudiowpatch':self.module});self.modules.start();self.addCleanup(self.modules.stop)
    def test_scans_during_capture_use_snapshot(self):
        stream=audio.open_pc_stream('pc:pulse',lambda *a:None)
        try:
            with ThreadPoolExecutor(4) as pool:
                scans=list(pool.map(lambda _:audio.devices(),range(20)))
            self.assertTrue(all(x==scans[0] and x for x in scans))
            self.assertEqual(self.starts,1)
        finally:stream.close()
        self.assertEqual(self.count,0)
        self.assertEqual(len(audio.devices()),1);self.assertEqual(self.starts,2)
    def test_concurrent_scan_and_open(self):
        with ThreadPoolExecutor(2) as pool:
            scan=pool.submit(audio.devices);opening=pool.submit(audio.open_pc_stream,'pc:default',lambda *a:None)
            stream=opening.result()
            try:self.assertTrue(scan.result());self.assertEqual(self.peak,1)
            finally:stream.close()
        self.assertEqual(self.count,0)
    def test_failure_does_not_hold_native_instance(self):
        self.fail=True
        with self.assertRaises(OSError):audio.open_pc_stream('pc:default',lambda *a:None)
        self.assertEqual(self.count,0);self.assertIsNone(audio._pa_owner)
        self.fail=False;stream=audio.open_pc_stream('pc:default',lambda *a:None);stream.close()
        self.assertEqual(self.count,0)
