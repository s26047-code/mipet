using System;
using System.IO;
using System.Text.Json;

namespace mipet
{
    public class PetSettings
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "캐릭터 1";
        public bool IsVisible { get; set; } = true;
        public bool HeadOnTop { get; set; } = true;
        public double Scale { get; set; } = 1.0;
        public double FlingPower { get; set; } = 0.5;
        public double MaxAngle { get; set; } = 45;
        public bool ReverseFling { get; set; } = true;
        public string? SittingBodyPath { get; set; }
        public string? HeadOpenPath { get; set; }
        public string? HeadClosedPath { get; set; }
        public string? GrabbedImagePath { get; set; }
        public string? FallingImagePath { get; set; }
        public string? LandedImagePath { get; set; }
        public const double Damping = 3.0;
        public const double SpringStrength = 60;
        public const double IdleWiggle = 1.5;
        private static string Folder => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "mipet");
        private static string FilePath => Path.Combine(Folder, "settings.json");
        private static string BackupPath => FilePath + ".bak";
        private static string TempPath => FilePath + ".tmp";

        // 저장 파일이 아예 없으면 빈 목록, 있는데 읽을 수 없으면 예외
        public static List<PetSettings> LoadAll()
        {
            if (!File.Exists(FilePath) && !File.Exists(BackupPath)) return new();

            try
            {
                return Read(FilePath);
            }
            catch (Exception ex) when (File.Exists(BackupPath))
            {
                Log("설정 파일을 읽지 못해 백업을 사용합니다: " + ex.Message);
                var pets = Read(BackupPath);
                // 손상된 파일은 따로 보관하고, 정상 백업을 덮어쓰지 않게 치움
                if (File.Exists(FilePath))
                    File.Move(FilePath, FilePath + $".broken-{DateTime.Now:yyyyMMdd-HHmmss}");
                return pets;
            }
        }

        private static List<PetSettings> Read(string path)
        {
            string json = File.ReadAllText(path);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
                return JsonSerializer.Deserialize<List<PetSettings>>(json)
                       ?? throw new InvalidDataException("설정 내용이 비어 있습니다.");

            // 예전 형식(캐릭터 1개)
            var old = JsonSerializer.Deserialize<PetSettings>(json)
                      ?? throw new InvalidDataException("설정 내용이 비어 있습니다.");
            if (string.IsNullOrWhiteSpace(old.Id)) old.Id = Guid.NewGuid().ToString("N");
            old.Name = "캐릭터 1";
            return new() { old };
        }

        // 임시 파일에 다 쓴 다음 교체: 쓰는 도중 꺼져도 기존 파일이 남음
        public static void SaveAll(IEnumerable<PetSettings> pets)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                byte[] data = JsonSerializer.SerializeToUtf8Bytes(
                    pets, new JsonSerializerOptions { WriteIndented = true });

                using (var stream = new FileStream(TempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(data);
                    stream.Flush(flushToDisk: true);
                }

                if (File.Exists(FilePath)) File.Replace(TempPath, FilePath, BackupPath);
                else File.Move(TempPath, FilePath);
            }
            catch (Exception ex)
            {
                Log("설정 저장 실패: " + ex.Message);
            }
        }

        // %AppData%\mipet\error.log
        public static void Log(string message)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.AppendAllText(Path.Combine(Folder, "error.log"),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
            }
            catch { }
        }
    }
}
