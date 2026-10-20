using CommunityToolkit.Mvvm.ComponentModel;

namespace VeeyaDB.Entry.ViewModels;

/// <summary>
/// 工作区标签基类。查询标签与表设计标签共用。
/// </summary>
public abstract partial class WorkspaceTabViewModel : ObservableObject
{
    /// <summary>标签标题。</summary>
    public abstract string Title { get; }

    /// <summary>是否允许关闭。</summary>
    public virtual bool CanClose => true;
}
