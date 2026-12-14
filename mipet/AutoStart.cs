using System;
using System.Diagnostics;
using Microsoft.Win32;
using System.IO;

namespace mipet
{
    // Windows 시작 시 자동 실행 등록/해제
    public static class AutoStart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        // 작업 관리자 > 시작 앱에서 "사용 안 함"으로 바꾼 상태가 저장되는 곳
        private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        private const string AppName = "mipet";

        private static bool IsBlockedByWindows()
        {
            using var key = Registry.CurrentUser.OpenSubKey(ApprovedKey, false);
            // 첫 바이트가 홀수면 사용 안 함
            return key?.GetValue(AppName) is byte[] { Length: > 0 } data && (data[0] & 1) == 1;
        }

        // 등록된 exe가 없어졌으면(폴더 이동 등) 지금 실행한 exe로 갱신
        public static void RepairPath()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
                if (key?.GetValue(AppName) is string command && !File.Exists(command.Trim('"')))
                    key.SetValue(AppName, $"\"{ExePath}\"", RegistryValueKind.String);
            }
            catch (Exception ex)
            {
                PetSettings.Log("자동 시작 경로 갱신 실패: " + ex.Message);
            }
        }

        // 지금 실행 중인 exe의 경로
        private static string ExePath
        {
            get
            {
                return Environment.ProcessPath
                       ?? Process.GetCurrentProcess().MainModule?.FileName
                       ?? "";
            }
        }

        // 자동 실행이 등록되어 있는가?
        public static bool IsEnabled()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
                string? registeredPath = key?.GetValue(AppName) as string;

                return !IsBlockedByWindows() && string.Equals(
                    registeredPath?.Trim('"'),
                    ExePath,
                    StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static bool SetEnabled(bool enable, out string? error)
        {
            error = null;

            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunKey, true);
                if (key == null)
                    throw new InvalidOperationException("자동 시작 레지스트리 키를 열 수 없습니다.");

                if (enable)
                {
                    string exePath = ExePath;

                    if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
                        throw new FileNotFoundException("실행 중인 mipet.exe 경로를 찾을 수 없습니다.", exePath);

                    string command = $"\"{exePath}\"";
                    key.SetValue(AppName, command, RegistryValueKind.String);

                    string? savedCommand = key.GetValue(AppName) as string;
                    if (!string.Equals(savedCommand, command, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("자동 시작 경로 저장을 확인하지 못했습니다.");

                    // 작업 관리자에서 꺼 둔 상태를 해제
                    using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, true);
                    approved?.DeleteValue(AppName, false);
                }
                else
                {
                    key.DeleteValue(AppName, false);
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}