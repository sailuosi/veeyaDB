using System.Windows;
using System.Windows.Controls;
using VeeyaDB.Core;

namespace VeeyaDB.Entry;

/// <summary>
/// 完整编辑一列的表单对话框。
/// </summary>
public partial class ColumnDesignWindow : HandyControl.Controls.Window
{
    private readonly ColumnDesignModel _draft;
    private readonly bool _canEdit;

    public ColumnDesignWindow(ColumnDesignModel draft, IReadOnlyList<string> dataTypes, bool canEdit)
    {
        InitializeComponent();
        _draft = draft;
        _canEdit = canEdit;
        TypeBox.ItemsSource = dataTypes;
        LoadFromDraft();
        SetEditable(canEdit);
        Title = canEdit ? "编辑列" : "查看列";
        OkButton.Content = canEdit ? "确定" : "关闭";
        OkButton.IsCancel = !canEdit;
    }

    /// <summary>确认后的列草稿。</summary>
    public ColumnDesignModel Result => _draft;

    private void LoadFromDraft()
    {
        NameBox.Text = _draft.Name;
        TypeBox.Text = _draft.DataType;
        LengthBox.Text = _draft.MaxLength.ToString();
        PrecisionBox.Text = _draft.Precision.ToString();
        ScaleBox.Text = _draft.Scale.ToString();
        NullableBox.IsChecked = _draft.IsNullable;
        PrimaryBox.IsChecked = _draft.IsPrimary;
        IdentityBox.IsChecked = _draft.IsIdentity;
        DefaultBox.Text = _draft.DefaultValue;
        CommentBox.Text = _draft.Comment;
        FullTypePreview.Text = _draft.ResolveTypeFull();
    }

    private void SetEditable(bool canEdit)
    {
        NameBox.IsEnabled = canEdit;
        TypeBox.IsEnabled = canEdit;
        LengthBox.IsEnabled = canEdit;
        PrecisionBox.IsEnabled = canEdit;
        ScaleBox.IsEnabled = canEdit;
        NullableBox.IsEnabled = canEdit;
        PrimaryBox.IsEnabled = canEdit;
        IdentityBox.IsEnabled = canEdit;
        DefaultBox.IsEnabled = canEdit;
        CommentBox.IsEnabled = canEdit;
    }

    private void OnTypeLostFocus(object sender, RoutedEventArgs e)
    {
        if (!_canEdit)
        {
            return;
        }

        _draft.ApplyTypeText(TypeBox.Text);
        TypeBox.Text = _draft.DataType;
        LengthBox.Text = _draft.MaxLength.ToString();
        PrecisionBox.Text = _draft.Precision.ToString();
        ScaleBox.Text = _draft.Scale.ToString();
        FullTypePreview.Text = _draft.ResolveTypeFull();
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        if (!_canEdit)
        {
            DialogResult = false;
            Close();
            return;
        }

        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            MessageBox.Show(this, "列名不能为空。", "编辑列", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _draft.Name = NameBox.Text.Trim();
        _draft.ApplyTypeText(TypeBox.Text);
        _draft.MaxLength = ParseInt(LengthBox.Text);
        _draft.Precision = ParseInt(PrecisionBox.Text);
        _draft.Scale = ParseInt(ScaleBox.Text);
        _draft.IsNullable = NullableBox.IsChecked == true;
        _draft.IsPrimary = PrimaryBox.IsChecked == true;
        _draft.IsIdentity = IdentityBox.IsChecked == true;
        _draft.DefaultValue = DefaultBox.Text ?? string.Empty;
        _draft.Comment = CommentBox.Text ?? string.Empty;
        _draft.DataTypeFull = _draft.ResolveTypeFull();

        DialogResult = true;
        Close();
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private static int ParseInt(string? text) =>
        int.TryParse(text?.Trim(), out var value) && value >= 0 ? value : 0;
}
