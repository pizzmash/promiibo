using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class Desktop : Form
{
    readonly FlowLayoutPanel actions = new FlowLayoutPanel { Dock=DockStyle.Fill, AutoSize=true };
    readonly Label state = new Label {Text="Connect the controller via USB.", AutoSize=true};
    readonly Label tag = new Label {Text="Tag not checked", AutoSize=true};
    readonly Label result = new Label {Text="Ready", AutoSize=true};
    readonly TextBox output = new TextBox {Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,
        ScrollBars=ScrollBars.Both,WordWrap=false};
    readonly ProgressBar progress = new ProgressBar {Dock=DockStyle.Fill,Height=8};
    readonly TextBox key = new TextBox {Dock=DockStyle.Fill,ReadOnly=true};
    readonly TextBox dump = new TextBox {Dock=DockStyle.Fill,ReadOnly=true};
    readonly TableLayoutPanel inputs = new TableLayoutPanel {Dock=DockStyle.Fill,AutoSize=true,ColumnCount=3};
    bool busy;

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new Desktop());
    }

    Desktop()
    {
        Text="ProMiibo";
        Font=new Font("Segoe UI",10);
        MinimumSize=new Size(680,540);
        Size=new Size(860,620);
        StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.Dpi;
        var panel=new TableLayoutPanel {Dock=DockStyle.Fill,Padding=new Padding(16),ColumnCount=1,RowCount=9};
        Controls.Add(panel);
        for (int i=0;i<9;i++) panel.RowStyles.Add(i==8 ? new RowStyle(SizeType.Percent,100) : new RowStyle(SizeType.AutoSize));
        panel.Controls.Add(new Label {Text="Nintendo Switch 2 Pro Controller",AutoSize=true,Font=new Font(Font,FontStyle.Bold)},0,0);
        panel.Controls.Add(state,0,1);
        panel.Controls.Add(tag,0,2);
        inputs.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        inputs.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        AddPicker("Key file",key);
        AddPicker("amiibo BIN",dump);
        panel.Controls.Add(inputs,0,3);
        panel.Controls.Add(actions,0,4);
        AddAction("Check USB","probe");
        AddAction("Check blank tag","check-blank");
        AddAction("Read amiibo","inspect");
        AddAction("Verify files","verify");
        AddAction("Check before writing","prepare");
        AddAction("Write amiibo","personalize");
        panel.Controls.Add(result,0,5);
        panel.Controls.Add(progress,0,6);
        var save=new Button {Text="Save log",AutoSize=true};
        save.Click+=(o,e)=>SaveLog();
        panel.Controls.Add(save,0,7);
        panel.Controls.Add(output,0,8);
        FormClosing+=(o,e)=>{if (busy) e.Cancel=true;};
        Program.DisplayLog=line=>BeginInvoke((Action)(()=>Log(line)));
        FormClosed+=(o,e)=>Program.DisplayLog=null;
    }

    void AddPicker(string label,TextBox box)
    {
        int row=inputs.RowCount++;
        var browse=new Button {Text="Browse…",AutoSize=true};
        inputs.Controls.Add(new Label {Text=label,AutoSize=true,Anchor=AnchorStyles.Left},0,row);
        inputs.Controls.Add(box,1,row);
        inputs.Controls.Add(browse,2,row);
        browse.Click+=(o,e)=>{
            using (var d=new OpenFileDialog {Title=label,Filter="BIN files (*.bin)|*.bin|All files (*.*)|*.*"})
                if (d.ShowDialog(this)==DialogResult.OK) box.Text=d.FileName;
        };
    }

    void AddAction(string label,string cmd)
    {
        var b=new Button {Text=label,AutoSize=true};
        actions.Controls.Add(b);
        b.Click+=async (o,e)=>await Execute(label,cmd);
    }

    async Task Execute(string label,string cmd)
    {
        if (busy) return;
        bool files=cmd=="prepare" || cmd=="verify" || cmd=="personalize";
        if (files && (key.Text.Length==0 || dump.Text.Length==0))
        { result.Text="Select a key file and an amiibo BIN file."; return; }
        var args=files ? new[]{cmd,key.Text,dump.Text} : new[]{cmd};
        busy=true;
        inputs.Enabled=actions.Enabled=false;
        result.Text=label+"…";
        progress.Style=ProgressBarStyle.Marquee;
        if (cmd!="verify") { state.Text="Checking USB connection…"; tag.Text="Tag not checked"; }
        try
        {
            Func<bool> confirm=()=>(bool)Invoke((Func<bool>)(()=>MessageBox.Show(this,
                "Writing will permanently dedicate this tag to the selected amiibo. Changes to the capability container, static and dynamic locks, and final configuration lock cannot be undone. If writing stops, some changes may already be permanent. Keep the tag in place until verification finishes. Continue?",
                "Confirm permanent changes",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes));
            int rc=await Task.Run(()=>Program.Run(args,false,cmd=="personalize" ? confirm : null));
            if (rc==0)
                result.Text=cmd=="personalize" ? "Write and readback verified. You can remove the tag." :
                    cmd=="prepare" ? "Data verified for this tag. You can remove it." : label+" completed.";
            else if (rc==2 && cmd=="personalize") result.Text="Write canceled.";
            else result.Text=label+" failed. See the log for details.";
        }
        catch (Exception ex) {result.Text="Operation failed ("+ex.GetType().Name+")";}
        finally {progress.Style=ProgressBarStyle.Blocks;inputs.Enabled=actions.Enabled=true;busy=false;}
    }

    void Log(string line)
    {
        output.AppendText(line+Environment.NewLine);
        int step=line.IndexOf("personalization_step=",StringComparison.Ordinal);
        if (step>=0)
        {
            progress.Style=ProgressBarStyle.Blocks;
            progress.Maximum=8;
            int n;
            if (int.TryParse(line.Substring(step+21).Split('/')[0],out n) && n>=1 && n<=8)
            { progress.Value=n; result.Text="Writing and verifying ("+n+"/8)"; }
        }
        int fw=line.IndexOf("firmware=",StringComparison.Ordinal);
        if (fw>=0) state.Text="USB connected  "+line.Substring(fw).Split(' ')[0];
        if (line.Contains("controller_absent") || line.Contains("device_disconnected")) state.Text="USB disconnected";
        if (line.Contains("tag_detected")) tag.Text="Tag detected";
        if (line.Contains("tag_not_observed")) tag.Text="No tag detected";
        if (line.Contains("static_lock_field_nonzero="))
            tag.Text="135 pages read. Static lock bits: "+Flag(line,"static_lock_field_nonzero=")+
                " | Dynamic lock bits: "+Flag(line,"dynamic_lock_field_nonzero=");
        if (line.Contains("tag_scan_finished")) result.Text="You can remove the tag. Verifying data…";
    }
    static string Flag(string line,string field) {return line.Contains(field+"True") ? "set" : "clear";}
    void SaveLog()
    {
        using (var d=new SaveFileDialog {Filter="Log files (*.log)|*.log",FileName="ProMiibo.log"})
            if (d.ShowDialog(this)==DialogResult.OK)
                try { File.WriteAllText(d.FileName,output.Text); }
                catch (Exception ex) {result.Text="Could not save log ("+ex.GetType().Name+")";}
    }
}
