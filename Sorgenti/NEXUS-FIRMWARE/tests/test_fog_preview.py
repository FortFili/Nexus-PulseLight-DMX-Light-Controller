import os
import unittest
from nexus.fog_layout import preview_geometry


class FogLayout(unittest.TestCase):
    def test_fixed_size_on_wide_windows(self):
        for width in (320,740,1280,1727,2560,3840):
            body,nozzle,badge,plume=preview_geometry(width,118)
            self.assertEqual(body[2:4],(126,34))
            self.assertLessEqual(plume,76)

    def test_no_intersections_or_clipping(self):
        for width in range(180,3841):
            for height in (118,150,240):
                body,nozzle,badge,plume=preview_geometry(width,height)
                for x,y,w,h in (body,nozzle,badge):
                    self.assertGreaterEqual(min(x,y,w,h),0)
                    self.assertLessEqual(x+w,width)
                    self.assertLessEqual(y+h,height)
                self.assertLessEqual(nozzle[0]+nozzle[2]+plume+10,badge[0])
                self.assertLess(body[1]+body[3]+8,height)

    def test_qt_paint_all_states(self):
        os.environ.setdefault('QT_QPA_PLATFORM','offscreen')
        try:
            from PySide6.QtWidgets import QApplication
        except ModuleNotFoundError as e:
            if e.name not in ('PySide6','PySide6.QtWidgets'): raise
            self.skipTest('Qt non disponibile')
        import sys
        from nexus.widgets import FogMachineWidget, PALETTES
        app=QApplication.instance() or QApplication([])
        errors=[];previous=sys.excepthook
        sys.excepthook=lambda *args:errors.append(str(args[1]))
        try:
            for palette in PALETTES.values():
                widget=FogMachineWidget(palette)
                for width in (180,320,1727,2560):
                    widget.resize(width,118)
                    for online,active in ((False,False),(False,True),(True,False),(True,True)):
                        widget.online=online;widget.active=active
                        widget.show();app.processEvents()
                        self.assertFalse(widget.grab().isNull())
                widget.close()
            self.assertFalse(errors,errors)
        finally:sys.excepthook=previous
