"""Real Qt smoke check, no ESP connection, no physical outputs."""
import os,sys,tempfile,copy
from pathlib import Path
root=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else Path(__file__).resolve().parents[1]
sys.path.insert(0,str(root))
os.environ['QT_QPA_PLATFORM']='offscreen'
from PySide6.QtWidgets import QApplication
from PySide6.QtGui import QPixmap
from unittest.mock import patch
from main import Splash
from nexus.audio import AudioEngine
from nexus.config import DEFAULT
from nexus.desk import Desk
from nexus.ui import Window,NAV
app=QApplication.instance() or QApplication([])
errors=[]
old_hook=sys.excepthook
sys.excepthook=lambda kind,value,tb:errors.append(str(value))
with tempfile.TemporaryDirectory() as temp,patch('nexus.ui.PROFILE',Path(temp)/'profile.json'),patch('nexus.ui.devices',return_value=[]):
    splash=Splash();splash.show();app.processEvents();splash.author.grab();splash.close()
    p=copy.deepcopy(DEFAULT);p['source']='esp:audio'
    desk=Desk(p,{},AudioEngine(p['audio']));window=Window(desk)
    try:
        window.show();app.processEvents()
        for i in range(len(NAV)):
            window.goto(i);app.processEvents();window.grab()
        assert window.stack.count()==len(NAV)==9
        window.goto(8);window.director_panel.refresh(__import__('time').monotonic())
    finally:window.close();app.processEvents()
sys.excepthook=old_hook
if errors:raise RuntimeError('Qt paint/callback: '+str(errors))
print('Splash, nove pagine Qt e chiusura: OK (simulazione offscreen)')
