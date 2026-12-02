using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Media.SpeechSynthesis;

namespace MathTutor.WinUI.Services;

/// <summary>
/// Puente de comunicación nativa con el lector de pantalla instalado en el sistema
/// (NVDA, JAWS o Narrador de Windows). Elimina por completo el uso de SAPI5 para respetar
/// la voz, el sintetizador y la velocidad configurados por el usuario en su lector de pantalla.
/// </summary>
public class SpeechService : IDisposable
{
    private const uint SPI_GETSCREENREADER = 0x0046;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, ref bool pvParam, uint fWinIni);

    [DllImport("nvdaControllerClient64.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int nvdaController_testIfRunning();

    [DllImport("nvdaControllerClient64.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int nvdaController_speakText(string text);

    [DllImport("nvdaControllerClient64.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int nvdaController_cancelSpeech();

    private bool _enabled = true;
    private bool _internalVoiceEnabled = true;
    private int _speechRate = -1;
    private int _speechVolume = 100;
    private object? _jawsComObject;
    private bool _jawsInitialized;
    private bool _jawsFailed;
    private bool _jawsDetected;
    private bool _nvdaClientDllAvailable = true;
    private bool _nvdaControllerActive;
    private SpeechSynthesizer? _internalSynthesizer;
    private MediaPlayer? _internalPlayer;
    private CancellationTokenSource? _internalSpeechCts;
    private long _screenReaderCacheTicks = -10000;
    private bool _cachedExternalScreenReaderActive;

    /// <summary>
    /// Canal A: Voz interna de respaldo mediante Windows.Media.SpeechSynthesis
    /// cuando no hay lector de pantalla externo activo.
    /// </summary>
    public bool IsInternalVoiceEnabled
    {
        get => _internalVoiceEnabled;
        set
        {
            _internalVoiceEnabled = value;
            if (!value)
            {
                StopInternalVoice();
            }
        }
    }

    /// <summary>
    /// Canal B: Integración con el lector de pantalla del sistema (NVDA, JAWS, Narrador).
    /// Activo por defecto y configurable de forma independiente al audio interno (F2).
    /// </summary>
    public bool IsScreenReaderIntegrationEnabled
    {
        get => _enabled;
        set => _enabled = value;
    }

    /// <summary>
    /// Acción delegada conectada por la ventana principal para disparar una notificación
    /// de Microsoft UI Automation (UIA), compatible de forma nativa con NVDA, JAWS y el
    /// Narrador de Windows a la velocidad exacta del usuario.
    /// El segundo parámetro indica si el anuncio es asertivo inmediato (true) o tras asentar foco (false).
    /// </summary>
    public Action<string, bool>? UiAutomationAnnouncer { get; set; }

    public bool Enabled
    {
        get => _enabled;
        set => _enabled = value;
    }

    /// <summary>
    /// Detecta cuál lector de pantalla se encuentra activo en el sistema operativo.
    /// </summary>
    public string GetActiveScreenReaderName()
    {
        try
        {
            if (Process.GetProcessesByName("nvda").Length > 0)
                return "NVDA";
            if (Process.GetProcessesByName("jfw").Length > 0)
                return "JAWS";
            if (Process.GetProcessesByName("Narrator").Length > 0)
                return "Narrador de Windows";

            bool screenReaderFlag = false;
            if (SystemParametersInfo(SPI_GETSCREENREADER, 0, ref screenReaderFlag, 0) && screenReaderFlag)
                return "Lector de Pantalla del Sistema";
        }
        catch
        {
        }

        return "UI Automation (NVDA / JAWS / Narrador)";
    }

    /// <summary>
    /// Indica si hay un lector de pantalla externo activo en el sistema.
    /// </summary>
    public bool IsExternalScreenReaderActive()
    {
        long now = Environment.TickCount64;
        if (now - _screenReaderCacheTicks < 3000)
        {
            return _cachedExternalScreenReaderActive;
        }

        bool active = false;
        try
        {
            if (Process.GetProcessesByName("nvda").Length > 0 ||
                Process.GetProcessesByName("jfw").Length > 0 ||
                Process.GetProcessesByName("Narrator").Length > 0)
            {
                active = true;
            }
            else
            {
                bool screenReaderFlag = false;
                if (SystemParametersInfo(SPI_GETSCREENREADER, 0, ref screenReaderFlag, 0) && screenReaderFlag)
                {
                    active = true;
                }
            }
        }
        catch
        {
        }

        _cachedExternalScreenReaderActive = active;
        _screenReaderCacheTicks = now;
        return active;
    }

    /// <summary>
    /// Envía el texto directamente al lector de pantalla del sistema (NVDA, JAWS o Narrador)
    /// respetando el sintetizador y la velocidad del usuario. Si no hay lector externo activo,
    /// reproduce la locución mediante el sintetizador interno de Windows (Canal A).
    /// </summary>
    public void Speak(string text, bool interruptPrevious = true, bool immediateLiveRegion = false)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        if (_enabled)
        {
            // 1. Si NVDA Controller Client DLL está presente y NVDA responde por RPC directo:
            if (TrySpeakViaNvdaController(text, interruptPrevious))
                return;

            // 2. Si JAWS está en ejecución y responde por su API COM nativa (FreedomScientific.JawsApi):
            if (TrySpeakViaJawsCom(text, interruptPrevious))
                return;

            // 3. Canal nativo universal de Windows (Microsoft UI Automation LiveRegionChanged):
            // Soportado nativamente por NVDA, JAWS y Narrador de Windows en WinUI 3 sin requerir DLLs externas.
            UiAutomationAnnouncer?.Invoke(text, immediateLiveRegion);
        }

        // 4. Canal A (respaldo interno): si no se detecta lector de pantalla externo activo,
        // sintetizar voz propia con Windows.Media.SpeechSynthesis.
        if (_internalVoiceEnabled && !IsExternalScreenReaderActive())
        {
            _ = SpeakInternalAsync(text, interruptPrevious);
        }
    }

    /// <summary>
    /// Reproduce locución exclusivamente en la voz interna (Canal A) cuando no hay
    /// lector de pantalla externo activo, sin emitir eventos UIA duplicados.
    /// </summary>
    public void SpeakInternalOnly(string text, bool interruptPrevious = true)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        if (_internalVoiceEnabled && !IsExternalScreenReaderActive())
        {
            _ = SpeakInternalAsync(text, interruptPrevious);
        }
    }

    /// <summary>
    /// Emite un anuncio prioritario asertivo (Tarea 4) que interrumpe locuciones previas y notifica de inmediato.
    /// </summary>
    public void SpeakAssertive(string text)
    {
        Speak(text, interruptPrevious: true, immediateLiveRegion: true);
    }

    /// <summary>
    /// Detiene la locución activa si el lector de pantalla lo permite por API directa.
    /// </summary>
    public void Stop()
    {
        if (_nvdaClientDllAvailable)
        {
            try
            {
                if (nvdaController_testIfRunning() == 0)
                {
                    nvdaController_cancelSpeech();
                }
            }
            catch (DllNotFoundException)
            {
                _nvdaClientDllAvailable = false;
            }
            catch
            {
            }
        }

        if (_jawsComObject != null)
        {
            try
            {
                _jawsComObject.GetType().InvokeMember("StopSpeech", BindingFlags.InvokeMethod, null, _jawsComObject, null);
            }
            catch
            {
            }
        }

        StopInternalVoice();
    }

    private bool TrySpeakViaNvdaController(string text, bool interrupt)
    {
        if (!_nvdaClientDllAvailable)
            return false;

        try
        {
            // Handshake RPC latched: tras una primera respuesta positiva se evita
            // el ping por cada locución (honestidad: si el latch está activo,
            // la locución por NVDA se intenta de forma directa).
            if (!(_nvdaControllerActive || nvdaController_testIfRunning() == 0))
                return false;

            if (interrupt)
            {
                nvdaController_cancelSpeech();
            }

            // El latch solo se activa con una locución real exitosa: si NVDA se
            // cierra durante la sesión, la siguiente locución reintenta el
            // handshake en lugar de fallar en silencio.
            bool spoken = nvdaController_speakText(text) == 0;
            _nvdaControllerActive = spoken;
            return spoken;
        }
        catch (DllNotFoundException)
        {
            _nvdaClientDllAvailable = false;
            _nvdaControllerActive = false;
        }
        catch (EntryPointNotFoundException)
        {
            _nvdaClientDllAvailable = false;
            _nvdaControllerActive = false;
        }
        catch
        {
            _nvdaControllerActive = false;
        }

        return false;
    }

    private bool TrySpeakViaJawsCom(string text, bool interrupt)
    {
        try
        {
            // La falla de vinculación COM (JAWS sin soporte de workspace COM moderno,
            // p. ej. licencia de pantalla inferior o DLL no registrada) se latching para
            // no repetir la creación del objeto COM en cada locución.
            if (_jawsFailed)
                return false;

            if (!_jawsDetected && Process.GetProcessesByName("jfw").Length == 0)
                return false;

            _jawsDetected = true;

            if (!_jawsInitialized)
            {
                _jawsInitialized = true;
                var jawsType = Type.GetTypeFromProgID("FreedomScientific.JawsApi");
                _jawsComObject = jawsType != null ? Activator.CreateInstance(jawsType) : null;
                if (_jawsComObject == null)
                {
                    _jawsFailed = true;
                    return false;
                }
            }

            if (_jawsComObject != null)
            {
                object? result = _jawsComObject.GetType().InvokeMember(
                    "SayString",
                    BindingFlags.InvokeMethod,
                    null,
                    _jawsComObject,
                    new object[] { text, interrupt });

                return result is true;
            }
        }
        catch (COMException)
        {
            _jawsFailed = true;
        }
        catch
        {
        }

        return false;
    }

    public void SetRate(int rate)
    {
        _speechRate = Math.Clamp(rate, -10, 10);
        ApplyInternalSynthesizerOptions();
    }

    public void SetVolume(int volume)
    {
        _speechVolume = Math.Clamp(volume, 0, 100);
        ApplyInternalSynthesizerOptions();
    }

    private void ApplyInternalSynthesizerOptions()
    {
        if (_internalSynthesizer == null) return;

        try
        {
            // Mapear SpeechRate (-10..10) a SpeakingRate (0.5..2.5) y SpeechVolume (0..100) a 0.0..1.0.
            double rate = _speechRate >= 0
                ? 1.0 + (_speechRate * 0.15)
                : 1.0 + (_speechRate * 0.05);
            _internalSynthesizer.Options.SpeakingRate = Math.Clamp(rate, 0.5, 6.0);
            _internalSynthesizer.Options.AudioVolume = Math.Clamp(_speechVolume / 100.0, 0.0, 1.0);
        }
        catch
        {
        }
    }

    private void EnsureInternalVoiceInitialized()
    {
        if (_internalSynthesizer == null)
        {
            _internalSynthesizer = new SpeechSynthesizer();
            var spanishVoice = SpeechSynthesizer.AllVoices
                .FirstOrDefault(v => v.Language.StartsWith("es", StringComparison.OrdinalIgnoreCase));
            if (spanishVoice != null)
            {
                _internalSynthesizer.Voice = spanishVoice;
            }
            ApplyInternalSynthesizerOptions();
        }

        if (_internalPlayer == null)
        {
            _internalPlayer = new MediaPlayer();
        }
    }

    private async Task SpeakInternalAsync(string text, bool interruptPrevious)
    {
        try
        {
            if (interruptPrevious)
            {
                StopInternalVoice();
            }

            EnsureInternalVoiceInitialized();
            if (_internalSynthesizer == null || _internalPlayer == null)
                return;

            var cts = new CancellationTokenSource();
            var previousCts = Interlocked.Exchange(ref _internalSpeechCts, cts);
            previousCts?.Cancel();
            previousCts?.Dispose();

            var stream = await _internalSynthesizer.SynthesizeTextToStreamAsync(text).AsTask(cts.Token);
            if (cts.IsCancellationRequested || !_internalVoiceEnabled)
            {
                stream.Dispose();
                return;
            }

            _internalPlayer.Source = MediaSource.CreateFromStream(stream, stream.ContentType);
            _internalPlayer.Play();
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
        }
    }

    private void StopInternalVoice()
    {
        var cts = Interlocked.Exchange(ref _internalSpeechCts, null);
        if (cts != null)
        {
            try
            {
                cts.Cancel();
                cts.Dispose();
            }
            catch
            {
            }
        }

        if (_internalPlayer != null)
        {
            try
            {
                _internalPlayer.Pause();
                _internalPlayer.Source = null;
            }
            catch
            {
            }
        }
    }

    public void Dispose()
    {
        StopInternalVoice();

        if (_internalPlayer != null)
        {
            try
            {
                _internalPlayer.Dispose();
            }
            catch
            {
            }
            _internalPlayer = null;
        }

        if (_internalSynthesizer != null)
        {
            try
            {
                _internalSynthesizer.Dispose();
            }
            catch
            {
            }
            _internalSynthesizer = null;
        }

        if (_jawsComObject != null)
        {
            try
            {
                Marshal.FinalReleaseComObject(_jawsComObject);
            }
            catch
            {
                // El RCW pudo liberarse ya o no ser un objeto COM real.
            }
            _jawsComObject = null;
        }

        // Permitir que una instancia reutilizada vuelva a detectar lectores.
        _jawsInitialized = false;
        _jawsFailed = false;
        _jawsDetected = false;
    }
}
