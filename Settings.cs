using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace FrostyDesktop
{
    internal sealed class Settings
    {
        public int Duration=68, Density=100;
        public bool Sparkle=true;
        static readonly string FileName=Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData),"FrostyDesktop","settings.txt");

        public static Settings Load() {
            try {
                string[] parts=File.ReadAllLines(FileName);
                int time,density;
                bool sparkle;
                if (parts.Length==3 && int.TryParse(parts[0],out time) && time>=20 && time<=150 &&
                    int.TryParse(parts[1],out density) && density>=40 && density<=180 &&
                    bool.TryParse(parts[2],out sparkle))
                    return new Settings{Duration=time,Density=density,Sparkle=sparkle};
            } catch (IOException) {} catch (UnauthorizedAccessException) {}
            return new Settings();
        }
        public void Edit() {
            using (Form form=new Form { Text="Frosty Desktop", Font=new Font("Segoe UI",10),
                ClientSize=new Size(388,290),FormBorderStyle=FormBorderStyle.FixedDialog,
                MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterScreen,
                AutoScaleDimensions=new SizeF(96,96),AutoScaleMode=AutoScaleMode.Dpi }) {
                var time=new TrackBar { Minimum=20,Maximum=150,Value=Duration,TickFrequency=10,
                    Left=15,Top=47,Width=358,LargeChange=10 };
                var density=new TrackBar { Minimum=40,Maximum=180,Value=Density,TickFrequency=10,
                    Left=15,Top=132,Width=358,LargeChange=10,SmallChange=5 };
                var speedLabel=new Label { Left=22,Top=19,Width=345 };
                var densityLabel=new Label { Left=22,Top=104,Width=345 };
                EventHandler refresh=delegate {
                    speedLabel.Text="Time to freeze     " + time.Value + " seconds";
                    densityLabel.Text="Crystal density     " + density.Value + "%";
                };
                time.ValueChanged+=refresh; density.ValueChanged+=refresh;
                refresh(null,null);
                var sparkle=new CheckBox { Text="Sparkling highlights",Checked=Sparkle,
                    AutoSize=true,Left=23,Top=189 };
                var reset=new Button { Text="Defaults",Left=23,Top=237,Width=93,Height=32 };
                reset.Click+=delegate { time.Value=68; density.Value=100; sparkle.Checked=true; };
                var save=new Button { Text="Save",Left=172,Top=237,Width=93,Height=32 };
                save.Click+=delegate {
                    try {
                        Directory.CreateDirectory(Path.GetDirectoryName(FileName));
                        File.WriteAllLines(FileName,new[]{time.Value.ToString(),density.Value.ToString(),sparkle.Checked.ToString()});
                        form.DialogResult=DialogResult.OK;
                    } catch (Exception ex) { MessageBox.Show(form,ex.Message,"Could not save settings"); }
                };
                var cancel=new Button { Text="Cancel",Left=273,Top=237,Width=93,Height=32,DialogResult=DialogResult.Cancel };
                form.Controls.AddRange(new Control[]{speedLabel,time,densityLabel,density,sparkle,reset,save,cancel});
                form.AcceptButton=save; form.CancelButton=cancel;
                form.ShowDialog();
            }
        }
    }
}
