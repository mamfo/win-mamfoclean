using System.ComponentModel;
using System.Runtime.CompilerServices;
using MamfoClean.Services;

namespace MamfoClean.Models;

public enum TargetGroup
{
    Browsers,
    Windows,
    RecycleBin
}

public enum CleanKind
{
    /// <summary>Apaga o conteúdo (recursivo) das pastas devolvidas por <see cref="CleanTarget.Resolve"/>.</summary>
    Directories,

    /// <summary>Apaga os ficheiros individuais devolvidos por <see cref="CleanTarget.Resolve"/>.</summary>
    Files,

    /// <summary>Esvazia a lixeira do utilizador.</summary>
    RecycleBin
}

/// <summary>Resultado da limpeza de um item.</summary>
public sealed record CleanResult(long FreedBytes, int FilesRemoved, int InUse, int SkippedAdmin, int Errors)
{
    public static readonly CleanResult Empty = new(0, 0, 0, 0, 0);
}

/// <summary>
/// Um item de limpeza: define o que é (definição) e o que aconteceu a ele (estado),
/// para que a interface possa mostrar tamanho, seleção e último resultado.
/// </summary>
public sealed class CleanTarget : INotifyPropertyChanged
{
    private bool _isChecked;
    private long _sizeBytes = -1;
    private bool _isAvailable = true;
    private bool _isRunning;
    private string? _noticeKey;
    private CleanResult? _lastResult;

    public CleanTarget(
        string id,
        TargetGroup group,
        string nameKey,
        string descKey,
        CleanKind kind,
        Func<IReadOnlyList<string>> resolve,
        bool requiresAdmin = false,
        bool defaultChecked = true,
        IReadOnlyList<string>? processNames = null)
    {
        Id = id;
        Group = group;
        NameKey = nameKey;
        DescKey = descKey;
        Kind = kind;
        Resolve = resolve;
        RequiresAdmin = requiresAdmin;
        DefaultChecked = defaultChecked;
        ProcessNames = processNames ?? Array.Empty<string>();
        _isChecked = defaultChecked;

        // Etiqueta "requer admin" visível desde o início (sem esperar por uma análise).
        if (requiresAdmin && !Sys.IsElevated)
        {
            _noticeKey = "Tag.RequiresAdmin";
        }

        App.LanguageChanged += OnLanguageChanged;
    }

    public string Id { get; }
    public TargetGroup Group { get; }
    public string NameKey { get; }
    public string DescKey { get; }
    public CleanKind Kind { get; }
    public Func<IReadOnlyList<string>> Resolve { get; }
    public bool RequiresAdmin { get; }
    public bool DefaultChecked { get; }

    /// <summary>Processos que têm de estar fechados antes de limpar (ex.: "chrome").</summary>
    public IReadOnlyList<string> ProcessNames { get; }

    public string Name => App.L(NameKey);
    public string Description => App.L(DescKey);

    public bool IsChecked
    {
        get => _isChecked;
        set { if (Set(ref _isChecked, value)) Raise(nameof(CanSelect)); }
    }

    /// <summary>False quando o browser não está instalado.</summary>
    public bool IsAvailable
    {
        get => _isAvailable;
        set
        {
            if (Set(ref _isAvailable, value))
            {
                Raise(nameof(CanSelect));
                Raise(nameof(IsDimmed));
                NoticeKey = value ? _noticeKey : "Tag.NotInstalled";
            }
        }
    }

    public bool IsDimmed => !IsAvailable;

    /// <summary>-1 = ainda não analisado.</summary>
    public long SizeBytes
    {
        get => _sizeBytes;
        set { if (Set(ref _sizeBytes, value)) Raise(nameof(SizeText)); }
    }

    public string SizeText => SizeBytes < 0 ? "—" : Format.Bytes(SizeBytes);

    public bool IsRunning
    {
        get => _isRunning;
        set
        {
            if (Set(ref _isRunning, value))
            {
                NoticeKey = value ? "Tag.Running" : (RequiresAdmin && !Sys.IsElevated ? "Tag.RequiresAdmin" : null);
            }
        }
    }

    public string? NoticeKey
    {
        get => _noticeKey;
        private set
        {
            if (Set(ref _noticeKey, value))
            {
                Raise(nameof(HasNotice));
                Raise(nameof(NoticeText));
            }
        }
    }

    public bool HasNotice => NoticeKey is not null;

    public string? NoticeText => NoticeKey is null ? null : App.L(NoticeKey);

    public CleanResult? LastResult
    {
        get => _lastResult;
        set { if (Set(ref _lastResult, value)) Raise(nameof(ResultText)); }
    }

    public string? ResultText
    {
        get
        {
            if (LastResult is not { } r || (r.FilesRemoved == 0 && r.FreedBytes == 0)) return null;
            return App.Lf("Result.Freed", Format.Bytes(r.FreedBytes));
        }
    }

    /// <summary>Item pode ser marcado (ex.: browser instalado).</summary>
    public bool CanSelect => IsAvailable;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnLanguageChanged()
    {
        Raise(nameof(Name));
        Raise(nameof(Description));
        Raise(nameof(SizeText));
        Raise(nameof(NoticeText));
        Raise(nameof(ResultText));
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Raise(name);
        return true;
    }

    private void Raise([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
