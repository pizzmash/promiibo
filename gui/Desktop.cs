using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class Desktop : Form
{
    readonly FlowLayoutPanel actions = new FlowLayoutPanel { Dock=DockStyle.Fill, AutoSize=true };
    readonly Label state = new Label {Text="USB接続を確認してください", AutoSize=true};
    readonly Label tag = new Label {Text="タグ未確認", AutoSize=true};
    readonly Label result = new Label {Text="待機中", AutoSize=true};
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
        Font=new Font("Yu Gothic UI",10);
        MinimumSize=new Size(680,540);
        Size=new Size(860,620);
        StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.Dpi;
        var panel=new TableLayoutPanel {Dock=DockStyle.Fill,Padding=new Padding(16),ColumnCount=1,RowCount=9};
        Controls.Add(panel);
        for (int i=0;i<9;i++) panel.RowStyles.Add(i==8 ? new RowStyle(SizeType.Percent,100) : new RowStyle(SizeType.AutoSize));
        panel.Controls.Add(new Label {Text="Switch 2 Proコントローラー",AutoSize=true,Font=new Font(Font,FontStyle.Bold)},0,0);
        panel.Controls.Add(state,0,1);
        panel.Controls.Add(tag,0,2);
        inputs.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        inputs.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        AddPicker("鍵ファイル",key);
        AddPicker("amiibo BIN",dump);
        panel.Controls.Add(inputs,0,3);
        panel.Controls.Add(actions,0,4);
        AddAction("USB接続確認","probe");
        AddAction("白紙タグを確認","check-blank");
        AddAction("amiiboを読む","inspect");
        AddAction("ファイルを検証","verify");
        AddAction("書き込み前の照合・認識診断","prepare");
        AddAction("amiiboを書き込む","personalize");
        panel.Controls.Add(result,0,5);
        panel.Controls.Add(progress,0,6);
        var save=new Button {Text="詳細ログを保存",AutoSize=true};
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
        var browse=new Button {Text="選択…",AutoSize=true};
        inputs.Controls.Add(new Label {Text=label,AutoSize=true,Anchor=AnchorStyles.Left},0,row);
        inputs.Controls.Add(box,1,row);
        inputs.Controls.Add(browse,2,row);
        browse.Click+=(o,e)=>{
            using (var d=new OpenFileDialog {Title=label,Filter="BIN ファイル (*.bin)|*.bin|すべてのファイル (*.*)|*.*"})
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
        { result.Text="鍵ファイルとamiibo BINを選択してください。"; return; }
        var args=files ? new[]{cmd,key.Text,dump.Text} : new[]{cmd};
        busy=true;
        inputs.Enabled=actions.Enabled=false;
        result.Text=label+"を実行中…";
        progress.Style=ProgressBarStyle.Marquee;
        if (cmd!="verify") { state.Text="USB接続を確認中…"; tag.Text="タグ未確認"; }
        try
        {
            Func<bool> confirm=()=>(bool)Invoke((Func<bool>)(()=>MessageBox.Show(this,
                "このタグを選んだamiibo専用にします。CC、静的・動的ロックと設定ロックは元に戻せません。失敗時も一部の変更が残る可能性があります。完了までタグを固定してください。続けますか？",
                "不可逆な書き込みの確認",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes));
            int rc=await Task.Run(()=>Program.Run(args,false,cmd=="personalize" ? confirm : null));
            if (rc==0)
                result.Text=cmd=="personalize" ? "書き込み・読み戻し照合が完了しました。タグを離せます。" :
                    cmd=="prepare" ? "対象UIDで再認証できました。タグを離せます。" : label+"が完了しました。";
            else if (rc==2 && cmd=="personalize") result.Text="書き込みをキャンセルしました。";
            else result.Text=label+"を完了できませんでした。詳細ログを確認してください。";
        }
        catch (Exception ex) {result.Text="処理エラー ("+ex.GetType().Name+")";}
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
            { progress.Value=n; result.Text="書き込み・検証中（"+n+"/8）"; }
        }
        int fw=line.IndexOf("firmware=",StringComparison.Ordinal);
        if (fw>=0) state.Text="USB接続済み  "+line.Substring(fw).Split(' ')[0];
        if (line.Contains("controller_absent") || line.Contains("device_disconnected")) state.Text="USB未接続";
        if (line.Contains("tag_detected")) tag.Text="タグ検出済み";
        if (line.Contains("tag_not_observed")) tag.Text="タグ未検出";
        if (line.Contains("static_lock_field_nonzero="))
            tag.Text="135ページ読取済み　静的ロック値 "+Flag(line,"static_lock_field_nonzero=")+
                "　動的ロック値 "+Flag(line,"dynamic_lock_field_nonzero=");
        if (line.Contains("tag_scan_finished")) result.Text="タグを離せます。データを再認証中…";
    }
    static string Flag(string line,string field) {return line.Contains(field+"True") ? "あり" : "ゼロ";}
    void SaveLog()
    {
        using (var d=new SaveFileDialog {Filter="ログ (*.log)|*.log",FileName="ProMiibo.log"})
            if (d.ShowDialog(this)==DialogResult.OK)
                try { File.WriteAllText(d.FileName,output.Text); }
                catch (Exception ex) {result.Text="保存エラー ("+ex.GetType().Name+")";}
    }
}
