using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using MamfoClean.Models;
using MamfoClean.Services;

namespace MamfoClean.ViewModels;

/// <summary>Lógica da janela principal: análise, limpeza, idioma e atualizações.</summary>
public sealed class MainViewModel : INotifyPropertyChanged
{
    private CancellationTokenSource? _cts;

    private string _statusKey = "Status.Ready";
    private object? _statusArg;
    private double _progress;
    private bool _isIndeterminate;
    private bool _isBusy;
    private bool _isWorking;
    private string? _summaryText;
    private string? _updateStatusText;
    private UpdateInfo? _pendingUpdate;
    private bool _hasUpdate;
    private bool _isPt;
    private bool _isEn;

    public MainViewModel()
    {
        All = TargetCatalog.Create();

        BrowserTargets = new ObservableCollection<CleanTarget>(All.Where(t => t.Group == TargetGroup.Browsers));
        WindowsTargets = new ObservableCollection<CleanTarget>(All.Where(t => t.Group == TargetGroup.Windows));
        RecycleTargets = new ObservableCollection<CleanTarget>(All.Where(t => t.Group == TargetGroup.RecycleBin));

        RestoreSelection();

        // Mostra já a etiqueta "aberto" nos browsers que estão em execução.
        foreach (var t in All.Where(t => t.ProcessNames.Count > 0))
        {
            t.IsRunning = t.ProcessNames.Any(Sys.IsProcessRunning);
        }

        ScanCommand = new RelayCommand(async () => await ScanAsync(), () => !IsBusy);
        CleanCommand = new RelayCommand(async () => await CleanAsync(), () => !IsBusy && All.Any(t => t.IsChecked));
        CancelCommand = new RelayCommand(() => _cts?.Cancel(), () => IsWorking);
        SelectAllCommand = new RelayCommand(() => SetSelection(true));
        SelectNoneCommand = new RelayCommand(() => SetSelection(false));
        CheckUpdatesCommand = new RelayCommand(async () => await CheckUpdatesAsync(silent: false), () => !IsBusy);
        UpdateCommand = new RelayCommand(async () => await ApplyUpdateAsync(), () => !IsBusy);
        DismissUpdateCommand = new RelayCommand(() =>
        {
            HasUpdate = false;
            PendingUpdate = null;
        });
        ElevateCommand = new RelayCommand(RestartElevated);
        OpenSiteCommand = new RelayCommand(() => OpenUrl("https://mamfo.net"));

        IsPt = App.Language == "pt";
        IsEn = !IsPt;

        App.LanguageChanged += OnLanguageChanged;
    }

    // --------------------------------------------------------------- coleções

    public IReadOnlyList<CleanTarget> All { get; }
    public ObservableCollection<CleanTarget> BrowserTargets { get; }
    public ObservableCollection<CleanTarget> WindowsTargets { get; }
    public ObservableCollection<CleanTarget> RecycleTargets { get; }

    // --------------------------------------------------------------- comandos

    public RelayCommand ScanCommand { get; }
    public RelayCommand CleanCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand SelectAllCommand { get; }
    public RelayCommand SelectNoneCommand { get; }
    public RelayCommand CheckUpdatesCommand { get; }
    public RelayCommand UpdateCommand { get; }
    public RelayCommand DismissUpdateCommand { get; }
    public RelayCommand ElevateCommand { get; }
    public RelayCommand OpenSiteCommand { get; }

    // --------------------------------------------------------------- estado

    public string StatusText => _statusArg is null ? App.L(_statusKey) : App.Lf(_statusKey, _statusArg);

    public double Progress
    {
        get => _progress;
        private set => Set(ref _progress, value);
    }

    public bool IsIndeterminate
    {
        get => _isIndeterminate;
        private set => Set(ref _isIndeterminate, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (Set(ref _isBusy, value)) RaiseCommands();
        }
    }

    /// <summary>True enquanto há análise ou limpeza em curso (mostra o botão Cancelar).</summary>
    public bool IsWorking
    {
        get => _isWorking;
        private set
        {
            if (Set(ref _isWorking, value)) RaiseCommands();
        }
    }

    public string? SummaryText
    {
        get => _summaryText;
        private set => Set(ref _summaryText, value);
    }

    public bool IsElevated => Sys.IsElevated;

    public bool NeedsElevation => !IsElevated && WindowsTargets.Any(t => t.RequiresAdmin);

    public string VersionText => App.Lf("Footer.Version", UpdateService.CurrentText);

    public string YearText => DateTime.Now.Year.ToString();

    public string RightsText => App.Lf("Footer.Rights", YearText);

    public string MadeText => App.L("Footer.Made");

    // ---------------------------------------------------------- atualizações

    public UpdateInfo? PendingUpdate
    {
        get => _pendingUpdate;
        private set => Set(ref _pendingUpdate, value);
    }

    public bool HasUpdate
    {
        get => _hasUpdate;
        private set => Set(ref _hasUpdate, value);
    }

    public string? UpdateStatusText
    {
        get => _updateStatusText;
        private set => Set(ref _updateStatusText, value);
    }

    public string UpdateBannerTitle =>
        HasUpdate && PendingUpdate is not null
            ? App.Lf("Update.New", PendingUpdate.Version)
            : App.L("Update.New");

    public string UpdateBannerBody =>
        HasUpdate && PendingUpdate is not null
            ? App.Lf("Update.Body", PendingUpdate.Version)
            : string.Empty;

    // ---------------------------------------------------------------- idioma

    public bool IsPt
    {
        get => _isPt;
        private set => Set(ref _isPt, value);
    }

    public bool IsEn
    {
        get => _isEn;
        private set => Set(ref _isEn, value);
    }

    // ------------------------------------------------------------- ações

    private async Task ScanAsync()
    {
        var selected = SelectedTargets();
        if (selected.Count == 0)
        {
            SetStatus("Msg.NothingSelected");
            return;
        }

        IsBusy = true;
        IsWorking = true;
        IsIndeterminate = false;
        Progress = 0;
        SetStatus("Status.Scanning");
        SummaryText = null;
        _cts = new CancellationTokenSource();

        var progress = new Progress<ScanProgress>(p =>
        {
            if (p.Total > 0) Progress = p.Done * 100.0 / p.Total;
        });

        try
        {
            foreach (var t in selected)
            {
                t.IsRunning = t.ProcessNames.Any(Sys.IsProcessRunning);
            }

            await Scanner.AnalyzeAsync(selected, progress, _cts.Token);

            var total = selected.Sum(t => Math.Max(0, t.SizeBytes));
            SetStatus("Status.Analyzed", Format.Bytes(total));
        }
        catch (OperationCanceledException)
        {
            SetStatus("Status.Ready");
        }
        catch (Exception ex)
        {
            LogService.Write("analise", ex.Message);
            SetStatus("Status.Ready");
        }
        finally
        {
            _cts.Dispose();
            _cts = null;
            IsBusy = false;
            IsWorking = false;
            Progress = 0;
            IsIndeterminate = false;
            Raise(nameof(NeedsElevation));
        }
    }

    private async Task CleanAsync()
    {
        var selected = SelectedTargets();
        if (selected.Count == 0)
        {
            SetStatus("Msg.NothingSelected");
            return;
        }

        var estimated = selected.Sum(t => Math.Max(0, t.SizeBytes));
        var question = estimated > 0
            ? App.Lf("Msg.Confirm", Format.Bytes(estimated))
            : App.L("Msg.Confirm");

        var answer = MessageBox.Show(
            question,
            App.L("Msg.ConfirmTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (answer != MessageBoxResult.Yes) return;

        IsBusy = true;
        IsWorking = true;
        IsIndeterminate = estimated <= 0;
        Progress = 0;
        SetStatus("Status.Cleaning");
        _cts = new CancellationTokenSource();

        long freed = 0, files = 0, inUse = 0, skipped = 0, errors = 0;

        var progress = new Progress<CleanProgress>(p =>
        {
            if (estimated > 0)
            {
                Progress = Math.Min(100, p.Freed * 100.0 / estimated);
            }
        });

        try
        {
            foreach (var target in selected)
            {
                if (_cts.IsCancellationRequested) break;

                if (target.ProcessNames.Any(Sys.IsProcessRunning))
                {
                    target.IsRunning = true;
                    continue;
                }

                var result = await Task.Run(() => Cleaner.Clean(target, progress), _cts.Token);

                target.LastResult = result;
                target.SizeBytes = Math.Max(0, target.SizeBytes - result.FreedBytes);

                freed += result.FreedBytes;
                files += result.FilesRemoved;
                inUse += result.InUse;
                skipped += result.SkippedAdmin;
                errors += result.Errors;
            }

            if (freed == 0 && files == 0 && skipped == 0 && errors == 0)
            {
                SetStatus("Msg.NothingToClean");
                SummaryText = null;
            }
            else
            {
                SetStatus("Status.Cleaned", Format.Bytes(freed));
                SummaryText = BuildSummary(files, inUse, skipped, errors);
            }
        }
        catch (OperationCanceledException)
        {
            SetStatus("Status.Ready");
        }
        catch (Exception ex)
        {
            LogService.Write("limpeza", ex.Message);
            SetStatus("Status.Ready");
        }
        finally
        {
            _cts.Dispose();
            _cts = null;
            IsBusy = false;
            IsWorking = false;
            Progress = 0;
            IsIndeterminate = false;
            SaveSelection();
            Raise(nameof(NeedsElevation));
        }
    }

    private static string BuildSummary(long files, long inUse, long skipped, long errors)
    {
        var parts = new List<string> { App.Lf("Result.Files", Format.Number((int)Math.Min(files, int.MaxValue))) };
        if (inUse > 0) parts.Add(App.Lf("Result.InUse", Format.Number((int)Math.Min(inUse, int.MaxValue))));
        if (skipped > 0) parts.Add(App.Lf("Result.Skipped", Format.Number((int)Math.Min(skipped, int.MaxValue))));
        if (errors > 0) parts.Add(App.Lf("Result.Errors", Format.Number((int)Math.Min(errors, int.MaxValue))));
        return string.Join("  ·  ", parts);
    }

    private async Task CheckUpdatesAsync(bool silent)
    {
        IsBusy = true;
        UpdateStatusText = App.L("Update.Checking");

        try
        {
            var info = await UpdateService.CheckAsync();

            if (info is null)
            {
                HasUpdate = false;
                PendingUpdate = null;
                UpdateStatusText = silent ? null : App.Lf("Update.None", UpdateService.CurrentText);
            }
            else
            {
                PendingUpdate = info;
                HasUpdate = true;
                UpdateStatusText = null;
                Raise(nameof(UpdateBannerTitle));
                Raise(nameof(UpdateBannerBody));
            }
        }
        catch (Exception ex)
        {
            LogService.Write("atualizacao", ex.Message);
            HasUpdate = false;
            UpdateStatusText = silent ? null : App.L("Update.Fail");
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Verificação automática ao abrir a janela (silenciosa).</summary>
    public Task CheckOnStartupAsync() => CheckUpdatesAsync(silent: true);

    private async Task ApplyUpdateAsync()
    {
        if (PendingUpdate is not { } update) return;

        IsBusy = true;
        IsWorking = true;
        var progress = new Progress<double>(p =>
        {
            IsIndeterminate = false;
            Progress = p;
            UpdateStatusText = App.Lf("Update.Downloading", $"{p:0}%");
        });

        try
        {
            IsIndeterminate = true;
            var path = await UpdateService.DownloadAsync(update, progress);

            if (UpdateService.InstallAndRestart(path))
            {
                UpdateStatusText = null;
                await Task.Delay(1200);
                Application.Current.Shutdown();
            }
            else
            {
                UpdateStatusText = App.L("Update.Fail");
            }
        }
        catch (Exception ex)
        {
            LogService.Write("atualizacao", ex.Message);
            UpdateStatusText = App.L("Update.Fail");
        }
        finally
        {
            IsBusy = false;
            IsWorking = false;
            Progress = 0;
            IsIndeterminate = false;
        }
    }

    private void RestartElevated()
    {
        if (Sys.RelaunchElevated())
        {
            Application.Current.Shutdown();
        }
        else
        {
            MessageBox.Show(App.L("Msg.ElevateFail"), App.L("App.Title"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public void SetLanguage(string lang)
    {
        App.SetLanguage(lang);
        IsPt = App.Language == "pt";
        IsEn = !IsPt;
        OnLanguageChanged();
    }

    // -------------------------------------------------------------- suporte

    private List<CleanTarget> SelectedTargets() =>
        All.Where(t => t.IsChecked && t.IsAvailable).ToList();

    /// <summary>Guarda a seleção do utilizador (chamado ao fechar a janela).</summary>
    public void Save() => SaveSelection();

    private void SetSelection(bool value)
    {
        foreach (var t in All.Where(t => t.IsAvailable)) t.IsChecked = value;
        SaveSelection();
        RaiseCommands();
    }

    private void RestoreSelection()
    {
        var settings = SettingsService.Load();
        if (settings.Selected.Count == 0) return;

        var saved = new HashSet<string>(settings.Selected, StringComparer.OrdinalIgnoreCase);
        foreach (var t in All)
        {
            t.IsChecked = t.IsAvailable && saved.Contains(t.Id);
        }
    }

    private void SaveSelection()
    {
        var settings = SettingsService.Load();
        settings.Selected = All.Where(t => t.IsChecked).Select(t => t.Id).ToList();
        SettingsService.Save(settings);
    }

    private void SetStatus(string key, object? arg = null)
    {
        _statusKey = key;
        _statusArg = arg;
        Raise(nameof(StatusText));
    }

    private static void OpenUrl(string url)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url)
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            LogService.Write("link", ex.Message);
        }
    }

    private void OnLanguageChanged()
    {
        Raise(nameof(StatusText));
        Raise(nameof(SummaryText));
        Raise(nameof(VersionText));
        Raise(nameof(RightsText));
        Raise(nameof(MadeText));
        Raise(nameof(UpdateStatusText));
        Raise(nameof(UpdateBannerTitle));
        Raise(nameof(UpdateBannerBody));
        Raise(nameof(NeedsElevation));
    }

    private void RaiseCommands()
    {
        ScanCommand.RaiseCanExecuteChanged();
        CleanCommand.RaiseCanExecuteChanged();
        CancelCommand.RaiseCanExecuteChanged();
        CheckUpdatesCommand.RaiseCanExecuteChanged();
        UpdateCommand.RaiseCanExecuteChanged();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Raise([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Raise(name);
        return true;
    }
}
