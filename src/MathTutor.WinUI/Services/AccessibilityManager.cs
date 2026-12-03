using System;
using Microsoft.UI.Xaml;

using Microsoft.UI.Xaml.Media;
using Windows.UI;
using MathTutor.Core.Models;
using MathTutor.Core.Services;

namespace MathTutor.WinUI.Services;

/// <summary>
/// Administrador central de accesibilidad y cumplimiento WCAG 2.2 para la aplicación WinUI 3.
/// Maneja paletas de alto contraste, escala dinámica de fuentes, síntesis de voz y anuncios accesibles.
/// </summary>
public class AccessibilityManager
{
    private static AccessibilityManager? _instance;
    public static AccessibilityManager Instance => _instance ??= new AccessibilityManager();

    private HighContrastTheme? _themeBeforeSystemHighContrast;
    private HighContrastTheme? _activeSystemHighContrastTheme;
    public bool IsSystemThemeOverride { get; private set; }

    public UserProfile CurrentProfile { get; set; } = new();
    public SpeechService Speech { get; } = new();
    public AccessibleAudioCueService Audio { get; } = new();
    public ProfileStorageService Storage { get; } = new();

    /// <summary>
    /// Canal A (Controlado por F2): Audio y efectos acústicos internos del juego.
    /// </summary>
    public bool IsInternalAudioEnabled { get; set; } = true;

    /// <summary>
    /// Canal B (activo por defecto, configurable): Comunicación nativa hacia lectores de pantalla externos (NVDA, JAWS, Narrador).
    /// </summary>
    public bool IsScreenReaderIntegrationEnabled
    {
        get => Speech.IsScreenReaderIntegrationEnabled;
        set => Speech.IsScreenReaderIntegrationEnabled = value;
    }

    public event Action? ThemeChanged;
    public event Action? FontSizeChanged;
    public event Action<string>? AnnouncementMade;

    private AccessibilityManager()
    {
    }

    /// <summary>
    /// Aplica el perfil y sincroniza todos los subsistemas de accesibilidad.
    /// </summary>
    public void ApplyProfile(UserProfile profile)
    {
        CurrentProfile = profile;

        // Canal B: respeta la preferencia explícita del usuario.
        IsScreenReaderIntegrationEnabled = profile.Preferences.ScreenReaderAnnouncements;

        // Canal A: Audio interno del juego (controlado por F2 / preferencias)
        IsInternalAudioEnabled = profile.Preferences.EnableVoiceSynthesis;
        Audio.Enabled = IsInternalAudioEnabled;
        Audio.MusicEnabled = profile.Preferences.PlayAudioCues;
        Speech.IsInternalVoiceEnabled = IsInternalAudioEnabled;

        Speech.SetRate(profile.Preferences.SpeechRate);
        Speech.SetVolume(profile.Preferences.SpeechVolume);

        ApplyTheme(profile.Preferences.Theme);
        ApplyFontSize(profile.Preferences.FontSize);
    }

    /// <summary>
    /// Guarda el perfil actual y sus preferencias en disco.
    /// </summary>
    public void SaveCurrentProfile()
    {
        Storage.Save(CurrentProfile);
    }

    /// <summary>
    /// Intenta cargar un perfil previamente guardado. Retorna true si existía y se cargó exitosamente.
    /// </summary>
    public bool LoadSavedProfile()
    {
        var saved = Storage.Load();
        if (saved != null)
        {
            ApplyProfile(saved);
            return true;
        }
        return false;
    }

    private long _suppressFocusSpeechUntilTicks;

    public bool ShouldSuppressFocusSpeech => Environment.TickCount64 < _suppressFocusSpeechUntilTicks;

    public void SuppressFocusSpeech(int durationMs = 1500)
    {
        long target = Environment.TickCount64 + durationMs;
        if (target > _suppressFocusSpeechUntilTicks)
        {
            _suppressFocusSpeechUntilTicks = target;
        }
    }

    public void ClearFocusSpeechSuppression()
    {
        _suppressFocusSpeechUntilTicks = 0;
    }

    /// <summary>
    /// Programa el foco inicial tras emitir el anuncio de bienvenida/contenido
    /// para que los lectores de pantalla lean primero la pantalla y luego el control enfocado.
    /// </summary>
    public static void ScheduleDeferredFocus(Microsoft.UI.Xaml.FrameworkElement owner, Action focusAction, int delayMs = 150)
    {
        var timer = owner.DispatcherQueue?.CreateTimer();
        if (timer is null)
        {
            focusAction();
            return;
        }

        timer.Interval = TimeSpan.FromMilliseconds(delayMs);
        timer.IsRepeating = false;
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (owner.IsLoaded)
            {
                focusAction();
            }
        };
        timer.Start();
    }

    /// <summary>
    /// Envía un anuncio separando Canal B (lector de pantalla, según la preferencia)
    /// y Canal A (efectos de audio internos del juego, controlados por F2).
    /// </summary>
    public void Announce(string message, bool speak = true, bool playTone = false)
    {
        if (string.IsNullOrWhiteSpace(message)) return;

        AnnouncementMade?.Invoke(message);

        // Canal A: Solo reproduce pistas sonoras internas si F2 no las ha desactivado
        if (playTone && IsInternalAudioEnabled && Audio.Enabled)
        {
            Audio.PlayHintTone();
        }

        // Canal B / Canal A (voz interna de respaldo si no hay lector externo)
        if (speak && (IsScreenReaderIntegrationEnabled || IsInternalAudioEnabled))
        {
            SuppressFocusSpeech();
            Speech.Speak(message, interruptPrevious: true, immediateLiveRegion: false);
        }
    }

    /// <summary>
    /// Emite un anuncio asertivo prioritario e inmediato hacia el lector de pantalla (Tarea 4).
    /// </summary>
    public void AnnounceAssertive(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return;

        AnnouncementMade?.Invoke(message);

        if (IsScreenReaderIntegrationEnabled || IsInternalAudioEnabled)
        {
            SuppressFocusSpeech();
            Speech.SpeakAssertive(message);
        }
    }

    /// <summary>
    /// Cambia cíclicamente de esquema de contraste con la tecla rápida F3.
    /// </summary>
    public void CycleTheme()
    {
        var nextTheme = CurrentProfile.Preferences.Theme switch
        {
            HighContrastTheme.DefaultPlayful => HighContrastTheme.HighContrastDark,
            HighContrastTheme.HighContrastDark => HighContrastTheme.HighContrastLight,
            HighContrastTheme.HighContrastLight => HighContrastTheme.LowSensory,
            HighContrastTheme.LowSensory => HighContrastTheme.DefaultPlayful,
            _ => HighContrastTheme.DefaultPlayful
        };

        ApplyTheme(nextTheme);
        AnnounceAssertive(IsSystemThemeOverride
            ? $"El Contraste del Sistema de Windows está gestionando la apariencia; tu preferencia ({GetThemeDisplayName(nextTheme)}) se aplicará cuando se desactive el contraste del sistema."
            : $"Esquema de contraste cambiado a: {GetThemeDisplayName(nextTheme)}");
    }

    /// <summary>
    /// Cambia cíclicamente el tamaño de fuente con la tecla rápida F4.
    /// </summary>
    public void CycleFontSize()
    {
        var nextSize = CurrentProfile.Preferences.FontSize switch
        {
            FontSizeLevel.Normal => FontSizeLevel.Large,
            FontSizeLevel.Large => FontSizeLevel.ExtraLarge,
            FontSizeLevel.ExtraLarge => FontSizeLevel.Huge,
            FontSizeLevel.Huge => FontSizeLevel.Normal,
            _ => FontSizeLevel.Normal
        };

        ApplyFontSize(nextSize);
        AnnounceAssertive($"Tamaño de texto ajustado a: {GetFontSizeDisplayName(nextSize)}");
    }

    /// <summary>
    /// Conmuta temporalmente en la sesión toda la salida de voz y audio
    /// (lector de pantalla, voz interna y efectos - Tecla F2) sin borrar las
    /// preferencias guardadas del perfil.
    /// </summary>
    public void ToggleSpeech()
    {
        bool enableAll = !(IsInternalAudioEnabled || IsScreenReaderIntegrationEnabled);

        if (!enableAll)
        {
            Audio.ClearPendingCues();
            Audio.Enabled = false;
            Audio.MusicEnabled = false;

            const string muteMsg = "Voz, lector de pantalla y sonidos silenciados en esta sesión.";
            AnnouncementMade?.Invoke(muteMsg);
            if (IsScreenReaderIntegrationEnabled || IsInternalAudioEnabled)
            {
                Speech.SpeakAssertive(muteMsg);
            }

            IsInternalAudioEnabled = false;
            IsScreenReaderIntegrationEnabled = false;
            Speech.IsInternalVoiceEnabled = false;
            return;
        }

        bool profileVoice = CurrentProfile.Preferences.EnableVoiceSynthesis;
        bool profileSr = CurrentProfile.Preferences.ScreenReaderAnnouncements;
        bool profileAudio = CurrentProfile.Preferences.PlayAudioCues;

        IsInternalAudioEnabled = profileVoice || profileAudio;
        IsScreenReaderIntegrationEnabled = profileSr;
        Audio.Enabled = profileAudio;
        Audio.MusicEnabled = profileAudio;
        Speech.IsInternalVoiceEnabled = profileVoice;

        AnnounceAssertive("Audio y voz restaurados según la configuración del perfil.");
    }

    public void ApplySystemHighContrast(bool highContrast, bool useDarkScheme)
    {
        if (highContrast)
        {
            var systemTheme = useDarkScheme
                ? HighContrastTheme.HighContrastDark
                : HighContrastTheme.HighContrastLight;

            if (!IsSystemThemeOverride)
            {
                _themeBeforeSystemHighContrast = CurrentProfile.Preferences.Theme;
                IsSystemThemeOverride = true;
            }

            _activeSystemHighContrastTheme = systemTheme;
            ApplyTheme(systemTheme, savePreference: false);
            return;
        }

        if (IsSystemThemeOverride)
        {
            var restoreTheme = _themeBeforeSystemHighContrast ?? HighContrastTheme.DefaultPlayful;
            IsSystemThemeOverride = false;
            _activeSystemHighContrastTheme = null;
            _themeBeforeSystemHighContrast = null;
            ApplyTheme(restoreTheme);
        }
    }

    public void ApplyTheme(HighContrastTheme theme, bool savePreference = true)
    {
        if (savePreference)
        {
            CurrentProfile.Preferences.Theme = theme;

            if (IsSystemThemeOverride)
            {
                _themeBeforeSystemHighContrast = theme;
                theme = _activeSystemHighContrastTheme ?? theme;
            }
            else
            {
                _themeBeforeSystemHighContrast = null;
                _activeSystemHighContrastTheme = null;
            }
        }
        else if (!IsSystemThemeOverride)
        {
            _themeBeforeSystemHighContrast = CurrentProfile.Preferences.Theme;
            IsSystemThemeOverride = true;
        }

        var app = Application.Current;
        if (app == null) return;

        switch (theme)
        {
            case HighContrastTheme.HighContrastDark:
                // Negro absoluto con amarillo brillante y blanco (WCAG AAA > 15:1)
                SetResource("AppBackgroundBrush", new SolidColorBrush(Rgb(0, 0, 0)));
                SetResource("AppSurfaceBrush", new SolidColorBrush(Rgb(18, 18, 18)));
                SetResource("AppCardBrush", new SolidColorBrush(Rgb(28, 28, 28)));
                SetResource("AppTextPrimaryBrush", new SolidColorBrush(Rgb(255, 255, 0))); // Amarillo brillante
                SetResource("AppTextSecondaryBrush", new SolidColorBrush(Rgb(255, 255, 255))); // Blanco
                SetResource("AppAccentBrush", new SolidColorBrush(Rgb(255, 215, 0)));
                SetResource("AppFocusBorderBrush", new SolidColorBrush(Rgb(0, 255, 255))); // Cyan brillante
                SetResource("FocusVisualPrimaryBrush", new SolidColorBrush(Rgb(255, 255, 255)));
                SetResource("FocusVisualSecondaryBrush", new SolidColorBrush(Rgb(0, 0, 0)));
                SetResource("AppBorderBrush", new SolidColorBrush(Rgb(255, 255, 0)));
                SetResource("AppSuccessBrush", new SolidColorBrush(Rgb(50, 255, 50)));
                SetResource("AppOnAccentBrush", new SolidColorBrush(Rgb(0, 0, 0)));
                SetResource("AppOnSuccessBrush", new SolidColorBrush(Rgb(0, 0, 0)));
                SetResource("AppErrorBrush", new SolidColorBrush(Rgb(255, 120, 120))); // ≥ 7:1 sobre negro (AAA)
                break;

            case HighContrastTheme.HighContrastLight:
                // Blanco puro con negro absoluto (WCAG AAA > 21:1)
                SetResource("AppBackgroundBrush", new SolidColorBrush(Rgb(255, 255, 255)));
                SetResource("AppSurfaceBrush", new SolidColorBrush(Rgb(245, 245, 245)));
                SetResource("AppCardBrush", new SolidColorBrush(Rgb(235, 235, 235)));
                SetResource("AppTextPrimaryBrush", new SolidColorBrush(Rgb(0, 0, 0)));
                SetResource("AppTextSecondaryBrush", new SolidColorBrush(Rgb(20, 20, 20)));
                SetResource("AppAccentBrush", new SolidColorBrush(Rgb(0, 50, 200)));
                SetResource("AppFocusBorderBrush", new SolidColorBrush(Rgb(0, 0, 0)));
                SetResource("FocusVisualPrimaryBrush", new SolidColorBrush(Rgb(0, 0, 0)));
                SetResource("FocusVisualSecondaryBrush", new SolidColorBrush(Rgb(255, 255, 255)));
                SetResource("AppBorderBrush", new SolidColorBrush(Rgb(0, 0, 0)));
                SetResource("AppSuccessBrush", new SolidColorBrush(Rgb(0, 107, 0)));
                SetResource("AppOnAccentBrush", new SolidColorBrush(Rgb(255, 255, 255)));
                SetResource("AppOnSuccessBrush", new SolidColorBrush(Rgb(255, 255, 255)));
                SetResource("AppErrorBrush", new SolidColorBrush(Rgb(180, 0, 0)));
                break;

            case HighContrastTheme.LowSensory:
                // Tonos suaves y armónicos para TEA y TDAH (evita fatiga visual)
                SetResource("AppBackgroundBrush", new SolidColorBrush(Rgb(240, 244, 248)));
                SetResource("AppSurfaceBrush", new SolidColorBrush(Rgb(255, 255, 255)));
                SetResource("AppCardBrush", new SolidColorBrush(Rgb(230, 238, 245)));
                SetResource("AppTextPrimaryBrush", new SolidColorBrush(Rgb(28, 43, 62)));
                SetResource("AppTextSecondaryBrush", new SolidColorBrush(Rgb(55, 75, 100)));
                SetResource("AppAccentBrush", new SolidColorBrush(Rgb(30, 80, 120))); // ≥ 7:1 sobre fondo y tarjeta (AAA)
                SetResource("AppFocusBorderBrush", new SolidColorBrush(Rgb(180, 83, 9)));
                SetResource("FocusVisualPrimaryBrush", new SolidColorBrush(Rgb(0, 0, 0)));
                SetResource("FocusVisualSecondaryBrush", new SolidColorBrush(Rgb(255, 255, 255)));
                SetResource("AppBorderBrush", new SolidColorBrush(Rgb(102, 132, 160)));
                SetResource("AppSuccessBrush", new SolidColorBrush(Rgb(46, 139, 87)));
                SetResource("AppOnAccentBrush", new SolidColorBrush(Rgb(255, 255, 255)));
                SetResource("AppOnSuccessBrush", new SolidColorBrush(Rgb(0, 0, 0)));
                SetResource("AppErrorBrush", new SolidColorBrush(Rgb(150, 0, 0)));
                break;

            case HighContrastTheme.DefaultPlayful:
            default:
                // Diseño alegre, infantil pero con alto contraste verificado
                SetResource("AppBackgroundBrush", new SolidColorBrush(Rgb(248, 249, 255)));
                SetResource("AppSurfaceBrush", new SolidColorBrush(Rgb(255, 255, 255)));
                SetResource("AppCardBrush", new SolidColorBrush(Rgb(240, 243, 250)));
                SetResource("AppTextPrimaryBrush", new SolidColorBrush(Rgb(20, 25, 45)));
                SetResource("AppTextSecondaryBrush", new SolidColorBrush(Rgb(60, 70, 95)));
                SetResource("AppAccentBrush", new SolidColorBrush(Rgb(70, 45, 180))); // ≥ 7:1 sobre fondo y tarjeta (AAA)
                SetResource("AppFocusBorderBrush", new SolidColorBrush(Rgb(194, 65, 12)));
                SetResource("FocusVisualPrimaryBrush", new SolidColorBrush(Rgb(0, 0, 0)));
                SetResource("FocusVisualSecondaryBrush", new SolidColorBrush(Rgb(255, 255, 255)));
                SetResource("AppBorderBrush", new SolidColorBrush(Rgb(110, 125, 155)));
                SetResource("AppSuccessBrush", new SolidColorBrush(Rgb(11, 107, 54)));
                SetResource("AppOnAccentBrush", new SolidColorBrush(Rgb(255, 255, 255)));
                SetResource("AppOnSuccessBrush", new SolidColorBrush(Rgb(255, 255, 255)));
                SetResource("AppErrorBrush", new SolidColorBrush(Rgb(170, 0, 30))); // ≥ 7:1 sobre fondo (AAA)
                break;
        }

        ThemeChanged?.Invoke();
    }

    public void ApplyFontSize(FontSizeLevel level)
    {
        CurrentProfile.Preferences.FontSize = level;
        var app = Application.Current;
        if (app == null) return;

        double baseSize = level switch
        {
            FontSizeLevel.Normal => 18.0,
            FontSizeLevel.Large => 23.0,
            FontSizeLevel.ExtraLarge => 28.0,
            FontSizeLevel.Huge => 34.0,
            _ => 18.0
        };

        SetResource("AppBaseFontSize", baseSize);
        SetResource("AppSubHeaderFontSize", baseSize * 1.25);
        SetResource("AppHeaderFontSize", baseSize * 1.55);
        SetResource("AppTitleFontSize", baseSize * 1.95);

        FontSizeChanged?.Invoke();
    }

    private static Color Rgb(byte r, byte g, byte b) => new Color { A = 255, R = r, G = g, B = b };

    private static void SetResource(string key, object value)
    {
        if (Application.Current != null)
        {
            Application.Current.Resources[key] = value;
        }
    }

    private static string GetThemeDisplayName(HighContrastTheme theme) => theme switch
    {
        HighContrastTheme.DefaultPlayful => "Colorido Lúdico",
        HighContrastTheme.HighContrastDark => "Alto Contraste Negro y Amarillo",
        HighContrastTheme.HighContrastLight => "Alto Contraste Blanco y Negro",
        HighContrastTheme.LowSensory => "Baja Estimulación Sensorial",
        _ => "Estándar"
    };

    private static string GetFontSizeDisplayName(FontSizeLevel level) => level switch
    {
        FontSizeLevel.Normal => "Estándar",
        FontSizeLevel.Large => "Grande",
        FontSizeLevel.ExtraLarge => "Muy Grande",
        FontSizeLevel.Huge => "Gigante",
        _ => "Estándar"
    };
}

