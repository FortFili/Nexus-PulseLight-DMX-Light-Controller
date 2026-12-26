using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Text.Json;
using System.IO;
using PulseLight.Core;
using ShowModel = PulseLight.Core.Show;
using System.Globalization;
namespace PulseLight;
sealed partial class ConsoleWindow {
 bool SaveNow(){try{show.Validate();PersistDirectorPreferences();DmxUniverse.Validate(show.Fixtures);Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);var temp=path+".tmp";File.WriteAllText(temp,JsonSerializer.Serialize(show,new JsonSerializerOptions{WriteIndented=true}));File.Move(temp,path,true);status.Text=output==null?"PREVIEW  /  SHOW SAVED":"LIVE  /  SHOW SAVED";return true;}catch(Exception e){MessageBox.Show(e.Message,"Salvataggio");return false;}}
 void Save()=>SaveNow();

}
