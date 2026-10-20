namespace VeeyaDB.Entry;

/// <summary>
/// 表设计保存前展示将执行的 DDL。
/// </summary>
public partial class DdlConfirmWindow : HandyControl.Controls.Window
{
    public DdlConfirmWindow(string script)
    {
        InitializeComponent();
        ScriptBox.Text = script;
    }

    public bool Confirmed { get; private set; }

    private void OnConfirm(object sender, RoutedEventArgs e)
    {
        Confirmed = true;
        DialogResult = true;
        Close();
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        Confirmed = false;
        DialogResult = false;
        Close();
    }
}
