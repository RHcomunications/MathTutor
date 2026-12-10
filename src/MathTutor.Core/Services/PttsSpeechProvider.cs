using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MathTutor.Core.Services;

/// <summary>
/// Gestiona la resolución de ptts.exe, el caché persistente de archivos WAV
/// y la generación de locuciones en español con la voz Danae (hf://gradium/phonon-40m-es).
/// </summary>
public sealed class PttsSpeechProvider
{
    public const string DefaultModel = "hf://gradium/phonon-40m-es";
    public const string DefaultVoice = "Danae";
    public const string DefaultLanguage = "es";

    private const int MinValidWavBytes = 44;
    private const int MinValidOggBytes = 32;
    private readonly string _cacheDirectory;
    private readonly string? _explicitExecutablePath;
    private readonly IReadOnlyList<string> _preGeneratedVoiceDirectories;
    private readonly SemaphoreSlim _synthesisLock = new(1, 1);

    public PttsSpeechProvider(
        string? cacheDirectory = null,
        string? explicitExecutablePath = null,
        IEnumerable<string>? preGeneratedVoiceDirectories = null)
    {
        _cacheDirectory = string.IsNullOrWhiteSpace(cacheDirectory)
            ? GetDefaultCacheDirectory()
            : cacheDirectory;
        _explicitExecutablePath = explicitExecutablePath;
        _preGeneratedVoiceDirectories = preGeneratedVoiceDirectories is not null
            ? new List<string>(preGeneratedVoiceDirectories)
            : GetDefaultPreGeneratedVoiceDirectories();
    }

    public static IReadOnlyList<string> GetDefaultPreGeneratedVoiceDirectories()
    {
        var dirs = new List<string>();
        string baseDir = AppContext.BaseDirectory;
        if (!string.IsNullOrWhiteSpace(baseDir))
        {
            dirs.Add(Path.Combine(baseDir, "voices"));
            string? parent = Directory.GetParent(baseDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))?.FullName;
            if (!string.IsNullOrWhiteSpace(parent))
            {
                dirs.Add(Path.Combine(parent, "voices"));
            }
        }
        return dirs;
    }

    public static string GetDefaultCacheDirectory()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "MathTutor", "tts-cache", "ptts");
    }

    public string CacheDirectory => _cacheDirectory;

    /// <summary>
    /// Busca ptts.exe en ubicaciones conocidas sin requerir que esté empaquetado en el repositorio.
    /// </summary>
    public string? ResolveExecutablePath()
    {
        if (!string.IsNullOrWhiteSpace(_explicitExecutablePath))
        {
            return File.Exists(_explicitExecutablePath) ? _explicitExecutablePath : null;
        }

        foreach (string candidate in EnumerateCandidateExecutablePaths())
        {
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    public static IReadOnlyList<string> EnumerateCandidateExecutablePaths()
    {
        var candidates = new List<string>();

        string? envPath = Environment.GetEnvironmentVariable("MATHTUTOR_PTTS_PATH");
        if (!string.IsNullOrWhiteSpace(envPath))
        {
            candidates.Add(envPath.Trim());
        }

        string baseDir = AppContext.BaseDirectory;
        if (!string.IsNullOrWhiteSpace(baseDir))
        {
            candidates.Add(Path.Combine(baseDir, "ptts", "ptts.exe"));
            candidates.Add(Path.Combine(baseDir, "ptts.exe"));
        }

        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localAppData))
        {
            candidates.Add(Path.Combine(localAppData, "MathTutor", "ptts", "ptts.exe"));
        }

        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(userProfile))
        {
            candidates.Add(Path.Combine(userProfile, "ptts", "ptts.exe"));
        }

        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(pathEnv))
        {
            foreach (string dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = dir.Trim().Trim('"');
                if (!string.IsNullOrWhiteSpace(trimmed))
                {
                    candidates.Add(Path.Combine(trimmed, "ptts.exe"));
                }
            }
        }

        return candidates;
    }

    /// <summary>
    /// Calcula el identificador SHA-256 determinista para una frase dada.
    /// </summary>
    public static string ComputeTextHash(string text)
    {
        string normalized = text.Trim();
        string keyMaterial = $"{DefaultModel}|{DefaultVoice}|{DefaultLanguage}|no-quant|{normalized}";
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(keyMaterial));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>
    /// Calcula la ruta determinista en caché para una frase dada (.wav).
    /// </summary>
    public string GetCacheFilePath(string text) =>
        Path.Combine(_cacheDirectory, $"{ComputeTextHash(text)}.wav");

    /// <summary>
    /// Busca un audio .ogg pre-generado en la carpeta voices del paquete local.
    /// </summary>
    public string? FindPreGeneratedOggPath(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        string fileName = $"{ComputeTextHash(text)}.ogg";
        foreach (string dir in _preGeneratedVoiceDirectories)
        {
            if (string.IsNullOrWhiteSpace(dir))
                continue;

            string candidate = Path.Combine(dir, fileName);
            if (IsValidAudioFile(candidate, MinValidOggBytes))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    /// Busca una copia local ya descargada del modelo en la caché de Hugging Face
    /// para evitar consultas de red en cada invocación.
    /// </summary>
    public static string ResolveModelArgument()
    {
        try
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(userProfile))
            {
                string snapshotsDir = Path.Combine(
                    userProfile, ".cache", "huggingface", "hub",
                    "models--gradium--phonon-40m-es", "snapshots");
                if (Directory.Exists(snapshotsDir))
                {
                    foreach (string dir in Directory.GetDirectories(snapshotsDir))
                    {
                        if (File.Exists(Path.Combine(dir, "config.json")))
                        {
                            return dir;
                        }
                    }
                }
            }
        }
        catch
        {
        }

        return DefaultModel;
    }

    /// <summary>
    /// Construye la lista de argumentos para ptts.exe (calidad máxima sin --quant).
    /// </summary>
    public static IReadOnlyList<string> BuildArguments(string text, string outputWavPath) =>
        BuildArguments(text, outputWavPath, ResolveModelArgument());

    public static IReadOnlyList<string> BuildArguments(string text, string outputWavPath, string modelArgument) =>
        new[]
        {
            "--model", modelArgument,
            "--voice", DefaultVoice,
            "--lang", DefaultLanguage,
            "-o", outputWavPath,
            text
        };

    /// <summary>
    /// Busca un audio ya disponible (.ogg pre-generado en voices/ o .wav en caché local)
    /// sin invocar ptts.exe en tiempo real, para garantizar respuesta instantánea.
    /// </summary>
    public string? FindAvailableAudioPath(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        string? preGenerated = FindPreGeneratedOggPath(text);
        if (!string.IsNullOrWhiteSpace(preGenerated))
            return preGenerated;

        string cachePath = GetCacheFilePath(text);
        return IsValidWavFile(cachePath) ? cachePath : null;
    }

    /// <summary>
    /// Devuelve la ruta de un audio válido: primero .ogg pre-generado en voices/,
    /// luego .wav en caché local o generado con ptts.exe; o null para usar respaldo del sistema.
    /// </summary>
    public async Task<string?> GetOrGenerateWavAsync(
        string text,
        CancellationToken cancellationToken,
        int timeoutMs = 10000)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        string? preGenerated = FindPreGeneratedOggPath(text);
        if (!string.IsNullOrWhiteSpace(preGenerated))
        {
            return preGenerated;
        }

        string cachePath = GetCacheFilePath(text);
        if (IsValidWavFile(cachePath))
        {
            return cachePath;
        }

        string? exePath = ResolveExecutablePath();
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return null;
        }

        await _synthesisLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (IsValidWavFile(cachePath))
            {
                return cachePath;
            }

            Directory.CreateDirectory(_cacheDirectory);
            string tempPath = Path.Combine(_cacheDirectory, $".tmp_{Guid.NewGuid():N}.wav");

            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = exePath,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WorkingDirectory = Path.GetDirectoryName(exePath) ?? _cacheDirectory
                };

                foreach (string arg in BuildArguments(text.Trim(), tempPath))
                {
                    startInfo.ArgumentList.Add(arg);
                }

                using var process = Process.Start(startInfo);
                if (process is null)
                    return null;

                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(timeoutMs);

                try
                {
                    await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    TryKillProcess(process);
                    if (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    return null;
                }

                if (process.ExitCode != 0 || !IsValidWavFile(tempPath))
                {
                    return null;
                }

                File.Move(tempPath, cachePath, overwrite: true);
                return cachePath;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                return null;
            }
            finally
            {
                TryDeleteFile(tempPath);
            }
        }
        finally
        {
            _synthesisLock.Release();
        }
    }

    public static bool IsValidWavFile(string path) => IsValidAudioFile(path, MinValidWavBytes);

    public static bool IsValidAudioFile(string path, int minBytes)
    {
        try
        {
            if (!File.Exists(path))
                return false;

            var info = new FileInfo(path);
            return info.Length > minBytes;
        }
        catch
        {
            return false;
        }
    }

    private static void TryKillProcess(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
        }
    }
}
