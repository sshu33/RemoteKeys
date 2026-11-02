// File: src/RemoteKeys/Settings/AutoStart.cs
using Microsoft.Win32;

namespace RemoteKeys.Settings;

// ログオン時の自動起動。HKCU の Run に登録する（管理者権限は不要。仕様7.5）
// 起動するたびに今の実行ファイルの場所で登録し直すので、実行ファイルを移しても壊れない
public static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "RemoteKeys";

    public static bool Apply(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled)
            {
                key.SetValue(ValueName, $"\"{Environment.ProcessPath}\"");
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
            return true;
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException
                                    or System.Security.SecurityException)
        {
            Console.WriteLine($"Failed to update auto start: {e.Message}");
            return false;
        }
    }
}