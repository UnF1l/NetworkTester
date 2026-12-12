using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace NetworkTester.UI.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    const int MaxLogLines = 1000;

    const int MaxPacketTcp = 1_000_000;
    const int MaxPacketUdp = 65507;
    const long MaxCount = 1_000_000_000;
    const int MaxPause = 3_600_000;   

    [ObservableProperty] public partial string Ip { get; set; } = "127.0.0.1";
    [ObservableProperty] public partial string Port { get; set; } = "1111";

    [ObservableProperty] public partial string CountMin { get; set; } = "5";
    [ObservableProperty] public partial string CountMax { get; set; } = "5";
    [ObservableProperty] public partial string LengthMin { get; set; } = "28";
    [ObservableProperty] public partial string LengthMax { get; set; } = "100";
    [ObservableProperty] public partial string PauseMin { get; set; } = "200";
    [ObservableProperty] public partial string PauseMax { get; set; } = "700";

    [ObservableProperty] public partial bool IsTcp { get; set; } = true;
    [ObservableProperty] public partial bool IsUdp { get; set; } = false;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand), nameof(ReceiveCommand), nameof(StopCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty] public partial string StatsText { get; set; } = "";

    public ObservableCollection<string> LogLines { get; } = [];

    public MainViewModel()
    {
        Logger.MessageLogged += AppendLog;
        Logger.StatsUpdated += SetStats;
        Logger.ErrorOccurred += OnError;
        Tester.Finished += OnFinished;
    }

    bool CanStart() => !IsBusy;
    bool CanStop() => IsBusy;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task SendAsync()
    {
        Input? input = await ValidateAsync(sending: true);
        if (input is null) return;

        IsBusy = true;
        Tester.StartSend(IsTcp ? Protocol.TCP : Protocol.UDP, input.Ip, input.Port, input.CountMin, input.CountMax, input.LengthMin, input.LengthMax, input.PauseMin, input.PauseMax);
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task ReceiveAsync()
    {
        Input? input = await ValidateAsync(sending: false);
        if (input is null) return;

        StatsText = "";
        IsBusy = true;
        Tester.StartReceive(IsTcp ? Protocol.TCP : Protocol.UDP, input.Ip, input.Port);
    }

    [RelayCommand(CanExecute = nameof(CanStop))]
    private void Stop() => Tester.Stop();

    [RelayCommand]
    private void ClearLog()
    {
        LogLines.Clear();
        StatsText = "";
    }

    record Input(string Ip, int Port, long CountMin, long CountMax, int LengthMin, int LengthMax, int PauseMin, int PauseMax);

    async Task<Input?> ValidateAsync(bool sending)
    {
        List<string> errors = [];

        string ip = (Ip ?? "").Trim();
        if (!IsValidIPv4(ip))
            errors.Add("IP-адрес: введите IPv4-адрес вида 192.168.0.1.");

        if (!TryInt(Port, 1, 65535, out int port))
            errors.Add("Порт: целое число от 1 до 65535.");

        long cMin = 0, cMax = 0;
        int lMin = 0, lMax = 0, pMin = 0, pMax = 0;

        if (sending)
        {
            int maxLength = IsTcp ? MaxPacketTcp : MaxPacketUdp;

            bool okCMin = TryLong(CountMin, 1, MaxCount, out cMin);
            bool okCMax = TryLong(CountMax, 1, MaxCount, out cMax);
            if (!okCMin) errors.Add($"Количество пакетов «от»: целое число от 1 до {MaxCount}.");
            if (!okCMax) errors.Add($"Количество пакетов «до»: целое число от 1 до {MaxCount}.");
            if (okCMin && okCMax && cMax < cMin) errors.Add("Количество пакетов: «до» не может быть меньше «от».");

            bool okLMin = TryInt(LengthMin, 28, maxLength, out lMin);
            bool okLMax = TryInt(LengthMax, 28, maxLength, out lMax);
            if (!okLMin) errors.Add($"Длина пакета «от»: целое число от 28 до {maxLength} ({(IsTcp ? "TCP" : "UDP")}).");
            if (!okLMax) errors.Add($"Длина пакета «до»: целое число от 28 до {maxLength} ({(IsTcp ? "TCP" : "UDP")}).");
            if (okLMin && okLMax && lMax < lMin) errors.Add("Длина пакета: «до» не может быть меньше «от».");

            bool okPMin = TryInt(PauseMin, 0, MaxPause, out pMin);
            bool okPMax = TryInt(PauseMax, 0, MaxPause, out pMax);
            if (!okPMin) errors.Add($"Задержка «от»: целое число миллисекунд от 0 до {MaxPause}.");
            if (!okPMax) errors.Add($"Задержка «до»: целое число миллисекунд от 0 до {MaxPause}.");
            if (okPMin && okPMax && pMax < pMin) errors.Add("Задержка: «до» не может быть меньше «от».");
        }

        if (errors.Count > 0)
        {
            await Dialogs.ShowErrorAsync("Некорректные данные", string.Join("\n", errors));
            return null;
        }

        return new Input(ip, port, cMin, cMax, lMin, lMax, pMin, pMax);
    }

    static bool IsValidIPv4(string s) =>
        s.Split('.').Length == 4
        && IPAddress.TryParse(s, out var addr)
        && addr.AddressFamily == AddressFamily.InterNetwork;

    static bool TryInt(string? s, int min, int max, out int value) =>
        int.TryParse((s ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
        && value >= min && value <= max;

    static bool TryLong(string? s, long min, long max, out long value) =>
        long.TryParse((s ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
        && value >= min && value <= max;


    void AppendLog(string line) => Dispatcher.UIThread.Post(() =>
    {
        LogLines.Insert(0, line);
        if (LogLines.Count > MaxLogLines)
            LogLines.RemoveAt(LogLines.Count - 1);
    });

    void SetStats(string text) => Dispatcher.UIThread.Post(() => StatsText = text);

    void OnError(string message) =>
        _ = Dispatcher.UIThread.InvokeAsync(() => Dialogs.ShowErrorAsync("Ошибка", message));

    void OnFinished() => Dispatcher.UIThread.Post(() => IsBusy = false);
}
