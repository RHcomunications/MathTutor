using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MathTutor.Core.Services;
using Xunit;

namespace MathTutor.Tests;

public class PttsSpeechProviderTests
{
    [Fact]
    public void BuildArguments_UsesDanaeSpanishPhononWithoutQuant()
    {
        var args = PttsSpeechProvider.BuildArguments("Hola mundo", @"C:\cache\test.wav", PttsSpeechProvider.DefaultModel);

        Assert.Contains("--model", args);
        Assert.Contains("hf://gradium/phonon-40m-es", args);
        Assert.Contains("--voice", args);
        Assert.Contains("Danae", args);
        Assert.Contains("--lang", args);
        Assert.Contains("es", args);
        Assert.Contains("-o", args);
        Assert.Contains(@"C:\cache\test.wav", args);
        Assert.Equal("Hola mundo", args[^1]);
        Assert.DoesNotContain("--quant", args);
    }

    [Fact]
    public void GetCacheFilePath_IsDeterministicAndNormalized()
    {
        string tempCache = Path.Combine(Path.GetTempPath(), $"mathtutor_ptts_{Guid.NewGuid():N}");
        var provider = new PttsSpeechProvider(tempCache);

        string path1 = provider.GetCacheFilePath("Bienvenido a MathTutor");
        string path2 = provider.GetCacheFilePath("  Bienvenido a MathTutor  ");
        string pathOther = provider.GetCacheFilePath("Otra frase");

        Assert.Equal(path1, path2);
        Assert.NotEqual(path1, pathOther);
        Assert.EndsWith(".wav", path1);
    }

    [Fact]
    public async Task GetOrGenerateWavAsync_ReturnsCachedWavWithoutRunningExecutable()
    {
        string tempCache = Path.Combine(Path.GetTempPath(), $"mathtutor_ptts_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempCache);

        try
        {
            var provider = new PttsSpeechProvider(
                cacheDirectory: tempCache,
                explicitExecutablePath: Path.Combine(tempCache, "missing_ptts.exe"));

            string cachedPath = provider.GetCacheFilePath("Frase en caché");
            await File.WriteAllBytesAsync(cachedPath, new byte[64]);

            string? resolved = await provider.GetOrGenerateWavAsync("Frase en caché", CancellationToken.None);
            Assert.Equal(cachedPath, resolved);
        }
        finally
        {
            if (Directory.Exists(tempCache))
            {
                Directory.Delete(tempCache, recursive: true);
            }
        }
    }

    [Fact]
    public async Task GetOrGenerateWavAsync_ReturnsNullWhenExecutableMissingForSystemFallback()
    {
        string tempCache = Path.Combine(Path.GetTempPath(), $"mathtutor_ptts_{Guid.NewGuid():N}");
        try
        {
            var provider = new PttsSpeechProvider(
                cacheDirectory: tempCache,
                explicitExecutablePath: Path.Combine(tempCache, "missing_ptts.exe"));

            string? resolved = await provider.GetOrGenerateWavAsync("Frase nueva sin ejecutable", CancellationToken.None);
            Assert.Null(resolved);
        }
        finally
        {
            if (Directory.Exists(tempCache))
            {
                Directory.Delete(tempCache, recursive: true);
            }
        }
    }

    [Fact]
    public async Task GetOrGenerateWavAsync_PrefersPreGeneratedOggOverCacheAndExecutable()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"mathtutor_ptts_{Guid.NewGuid():N}");
        string voicesDir = Path.Combine(tempRoot, "voices");
        string cacheDir = Path.Combine(tempRoot, "cache");
        Directory.CreateDirectory(voicesDir);
        Directory.CreateDirectory(cacheDir);

        try
        {
            const string phrase = "Frase pregenerada en ogg";
            string oggPath = Path.Combine(voicesDir, $"{PttsSpeechProvider.ComputeTextHash(phrase)}.ogg");
            await File.WriteAllBytesAsync(oggPath, new byte[64]);

            var provider = new PttsSpeechProvider(
                cacheDirectory: cacheDir,
                explicitExecutablePath: Path.Combine(tempRoot, "missing_ptts.exe"),
                preGeneratedVoiceDirectories: new[] { voicesDir });

            string? resolved = await provider.GetOrGenerateWavAsync(phrase, CancellationToken.None);
            Assert.Equal(oggPath, resolved);
            Assert.Equal(oggPath, provider.FindAvailableAudioPath(phrase));
            Assert.Null(provider.FindAvailableAudioPath("Frase dinámica inexistente"));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }
}
