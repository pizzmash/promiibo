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
        AddAction("通常領域を書いて復元","trial-user-area");
        AddAction("Switch 2照合用に一時書込","console-check");
        AddAction("照合後に白紙へ復元","restore-user-area");
        AddAction("承認済みタグのCC試験","cc-trial");
        AddAction("CC試験の確認・通常領域復元","cc-recover");
        AddAction("認証設定後の本体照合","credential-console");
        AddAction("認証設定後の通常領域復元","credential-restore");
        AddAction("白紙タグで書き込み試験","test-page06");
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
        bool files=cmd=="prepare" || cmd=="verify" || cmd=="trial-user-area" || cmd=="console-check" || cmd=="restore-user-area" || cmd=="cc-trial" || cmd=="cc-recover";
        files |= cmd=="credential-console" || cmd=="credential-restore";
        if (files && (key.Text.Length==0 || dump.Text.Length==0))
        { result.Text="鍵ファイルとamiibo BINを選択してください。"; return; }
        if (cmd=="test-page06" && MessageBox.Show(this,
            "未使用の白紙タグのページ06に4バイトを書き、検証後に元に戻します。完了までタグを保持してください。実行しますか？",
            label,MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK) return;
        if (cmd=="trial-user-area" && MessageBox.Show(this,
            "同じ白紙タグの通常領域に選択データを書き、読み戻して元に戻します。復元完了までタグを動かさないでください。中断した場合は同じタグとファイルで再実行してください。",
            label,MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK) return;
        var args=files ? new[]{cmd,key.Text,dump.Text} : new[]{cmd};
        if (cmd=="cc-trial" && MessageBox.Show(this,
            "これまでの試験タグ1枚だけを置いてください。通常領域を書いて照合後、ページ03のCCを永久に変更します。工場出荷時のCCには戻せません。このタグで実行しますか？",
            label,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
        if (cmd=="console-check" && MessageBox.Show(this,
            "通常領域だけを一時的に書き込みます。本体で読み取った後は同じタグとファイルで「照合後に白紙へ復元」を実行してください。",
            label,MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK) return;
        busy=true;
        inputs.Enabled=actions.Enabled=false;
        result.Text=label+"を実行中…";
        progress.Style=ProgressBarStyle.Marquee;
        if (cmd!="verify") { state.Text="USB接続を確認中…"; tag.Text="タグ未確認"; }
        try
        {
            int rc=await Task.Run(()=>Program.Run(args,cmd=="cc-trial"));
            if (rc==0)
                result.Text=(cmd=="cc-recover" || cmd=="credential-restore") ? "通常領域の復元完了。タグを離せます。" :
                    (cmd=="console-check" || cmd=="cc-trial" || cmd=="credential-console") ? "タグを離せます。Switch 2で読み取りを確認してください。" :
                    cmd=="restore-user-area" ? "復元完了。タグを離せます。" :
                    cmd=="prepare" ? "新しいUIDで再認証できました。タグへの変更はありません。" :
                    (cmd=="test-page06" || cmd=="trial-user-area") ? "タグを離せます。試験前の内容と全ページが一致しました。" : label+"が完了しました。";
            else result.Text=label+"を完了できませんでした。詳細ログを確認してください。";
        }
        catch (Exception ex) {result.Text="処理エラー ("+ex.GetType().Name+")";}
        finally {progress.Style=ProgressBarStyle.Blocks;inputs.Enabled=actions.Enabled=true;busy=false;}
    }

    void Log(string line)
    {
        output.AppendText(line+Environment.NewLine);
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
