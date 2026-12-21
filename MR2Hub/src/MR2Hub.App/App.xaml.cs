using System.Windows;
using MR2Hub.Services;

namespace MR2Hub;

public partial class App : Application
{
    private Mutex? _instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        _instance = new Mutex(false, @"Local\MR2Hub.Preview", out var first);
        if (!first || HubUpdateService.OtherInstanceRunning())
        {
            MessageBox.Show("이미 MR2 Hub가 실행 중입니다. 작업 표시줄에서 기존 창을 열어 주세요.", "MR2 Hub");
            Shutdown();
            return;
        }
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.Dispose();
        base.OnExit(e);
    }
}
