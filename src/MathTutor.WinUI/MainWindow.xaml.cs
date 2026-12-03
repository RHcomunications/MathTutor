using System;
using System.Runtime.InteropServices;
using MathTutor.Core.Engine;
using MathTutor.Core.Models;
using MathTutor.Core.Services;
using MathTutor.WinUI.Navigation;
using MathTutor.WinUI.Services;
using MathTutor.WinUI.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Windows.Graphics;
using Windows.UI.ViewManagement;

namespace MathTutor.WinUI;

public sealed partial class MainWindow : Window
{
    private readonly AccessibilityManager _acc = AccessibilityManager.Instance;
    private readonly CurriculumService _curriculum = new();

    private PedagogicalTopic? _currentTopic;
    private string _lastSpokenMessage = string.Empty;
    private bool _isClosing;
    private bool _missionDialogOpen;
    private string? _missionDialogMessage;
    private AccessibilitySettings? _systemAccessibility;

    public NavigationService Navigation { get; }

    public MainWindow()
    {
        InitializeComponent();

        Navigation = new NavigationService(RootFrame);
        App.Navigation = Navigation;

        _acc.Speech.UiAutomationAnnouncer = RaiseScreenReaderAnnouncement;

        Navigation.TopicSelected += OpenTopicLesson;
        Navigation.MapRequested += OpenMap;
        Navigation.MenuRequested += OpenMenu;
        Navigation.ProfileCompleted += OnProfileCompleted;
        Navigation.ProfileCancelled += OnProfileCancelled;
        Navigation.StartGameRequested += OpenGame;
        Navigation.BackToMenuRequested += OpenMenu;
        Navigation.BackToLessonRequested += BackToLesson;
        Navigation.MissionCompleted += OnMissionCompleted;
        Navigation.ReviewFailedRequested += OpenReviewFailed;

        // Al cambiar de pantalla, las secuencias de audio pendientes de la
        // pantalla anterior no deben seguir sonando sobre la nueva.
        RootFrame.Navigating += (_, _) => _acc.Audio.ClearPendingCues();

        _acc.AnnouncementMade += Acc_AnnouncementMade;
        _acc.ThemeChanged += OnThemeChanged;
        _acc.FontSizeChanged += OnFontSizeChanged;

        try
        {
            _systemAccessibility = new AccessibilitySettings();
            _systemAccessibility.HighContrastChanged += OnSystemHighContrastChanged;
        }
        catch
        {
            _systemAccessibility = null;
        }

        RootGrid.Loaded += MainWindow_Loaded;
        RootGrid.GotFocus += RootGrid_GotFocus;
        Closed += MainWindow_Closed;

        // Publicar los atajos globales en el árbol de UIA para que lectores de
        // pantalla los anuncien al recorrer la ventana.
        AutomationProperties.SetAcceleratorKey(RootGrid, "F1, F2, F3, F4, F5, F6, Escape");
        RootGrid.PreviewKeyDown += RootGrid_PreviewKeyDown;
        RootGrid.PointerPressed += (_, _) => _acc.ClearFocusSpeechSuppression();
    }

    private void RootGrid_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        _acc.ClearFocusSpeechSuppression();

        switch (e.Key)
        {
            case Windows.System.VirtualKey.F1:
                e.Handled = true;
                if (_missionDialogOpen)
                    _acc.AnnounceAssertive(_missionDialogMessage ?? string.Empty);
                else
                    RepeatActiveViewVoice();
                break;
            case Windows.System.VirtualKey.F2:
                e.Handled = true;
                _acc.ToggleSpeech();
                break;
            case Windows.System.VirtualKey.F3:
                e.Handled = true;
                _acc.CycleTheme();
                break;
            case Windows.System.VirtualKey.F4:
                e.Handled = true;
                _acc.CycleFontSize();
                break;
            case Windows.System.VirtualKey.F5:
                if (!HasModalPopupOpen())
                {
                    e.Handled = true;
                    OpenProfile();
                }
                break;
            case Windows.System.VirtualKey.F6:
                if (!HasModalPopupOpen())
                {
                    e.Handled = true;
                    if (CanLeaveProfileWithoutSaving())
                    {
                        OpenMap();
                    }
                }
                break;
        }
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        RootGrid.Loaded -= MainWindow_Loaded;
        ApplyInitialWindowSize();

        bool hasSavedProfile = _acc.LoadSavedProfile();
        if (!hasSavedProfile)
        {
            _acc.ApplyProfile(new UserProfile { Name = string.Empty });
        }
        else
        {
            _acc.CurrentProfile.RecalculateStars();
        }

        UpdateTopStatus();
        ApplySystemHighContrast();

        if (hasSavedProfile)
        {
            OpenMenu();
        }
        else
        {
            OpenProfile();
        }

        // Request foreground once, after the initial layout and navigation are ready.
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isClosing) return;
            AppWindow.MoveInZOrderAtTop();
            Activate();
            SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(this));
        });
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr windowHandle);

    private void ApplyInitialWindowSize()
    {
        var scale = RootGrid.XamlRoot?.RasterizationScale ?? 1.0;
        var display = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
        var workArea = display?.WorkArea;

        var width = (int)Math.Round(1100 * scale);
        var height = (int)Math.Round(820 * scale);

        if (workArea is { } area)
        {
            width = Math.Min(width, area.Width);
            height = Math.Min(height, area.Height);
        }

        AppWindow.Resize(new SizeInt32(width, height));

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = Math.Min((int)Math.Round(800 * scale), width);
            presenter.PreferredMinimumHeight = Math.Min((int)Math.Round(600 * scale), height);
        }

        if (workArea is { } work)
        {
            var size = AppWindow.Size;
            var x = work.X + Math.Max(0, (work.Width - size.Width) / 2);
            var y = work.Y + Math.Max(0, (work.Height - size.Height) / 2);
            AppWindow.Move(new PointInt32(x, y));
        }
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        _isClosing = true;
        if (_systemAccessibility is not null)
        {
            _systemAccessibility.HighContrastChanged -= OnSystemHighContrastChanged;
        }
        _acc.Speech.Dispose();
    }

    private void OnSystemHighContrastChanged(AccessibilitySettings sender, object args)
    {
        DispatcherQueue.TryEnqueue(ApplySystemHighContrast);
    }

    private void ApplySystemHighContrast()
    {
        if (_systemAccessibility is null)
            return;

        bool highContrast = _systemAccessibility.HighContrast;
        string scheme = _systemAccessibility.HighContrastScheme ?? string.Empty;
        bool useDarkScheme = highContrast &&
            !scheme.Contains("White", StringComparison.OrdinalIgnoreCase) &&
            !scheme.Contains("#2", StringComparison.OrdinalIgnoreCase);

        _acc.ApplySystemHighContrast(highContrast, useDarkScheme);
    }

    private void OnProfileCompleted()
    {
        _acc.SaveCurrentProfile();
        UpdateTopStatus();
        OpenMenu();
    }

    private void OnProfileCancelled()
    {
        if (!_acc.Storage.Exists())
        {
            _acc.AnnounceAssertive("Debes completar la caracterización inicial para comenzar a explorar el Reino.");
            return;
        }
        UpdateTopStatus();
        OpenMenu();
    }

    private void OpenProfile()
    {
        Navigation.Navigate(typeof(ProfilePage));
    }

    private void OpenMenu()
    {
        UpdateTopStatus();

        if (Navigation.CurrentPageType == typeof(MenuPage) &&
            RootFrame.Content is MenuPage menuPage)
        {
            menuPage.RefreshData(announceWelcome: false);
            return;
        }

        Navigation.Navigate(typeof(MenuPage));
    }

    private void OpenMap()
    {
        Navigation.Navigate(typeof(MapPage));
    }

    private void OpenTopicLesson(string topicId)
    {
        var cachedTopic = _curriculum.GetAllTopics().Find(t => t.Id == topicId);
        if (cachedTopic is null)
            return;

        int targetCount = GetTargetExerciseCount(cachedTopic, _acc.CurrentProfile);
        var dynamicExercises = _curriculum.GenerateAdaptiveExercises(cachedTopic, _acc.CurrentProfile, targetCount);
        var sessionTopic = dynamicExercises.Count > 0
            ? cachedTopic.CloneWithExercises(dynamicExercises)
            : cachedTopic.CloneWithExercises(new List<Exercise>(cachedTopic.Exercises));

        _currentTopic = sessionTopic;
        Navigation.Navigate(typeof(LessonPage), new LessonNavigationArgs(sessionTopic));
    }

    private static int GetTargetExerciseCount(PedagogicalTopic topic, UserProfile profile)
    {
        if (topic.Level == AcademicLevel.Kindergarten)
        {
            int matchingCurated = topic.Exercises.Count(e => profile.Age >= e.TargetAgeMin && profile.Age <= e.TargetAgeMax);
            return matchingCurated > 0 ? Math.Max(3, matchingCurated) : Math.Max(3, topic.Exercises.Count);
        }

        return Math.Max(3, topic.Exercises.Count);
    }

    private void OpenReviewFailed()
    {
        var failed = _curriculum.GetFailedExercisesForReview(_acc.CurrentProfile);
        if (failed.Count == 0)
        {
            _acc.AnnounceAssertive("No tienes ejercicios fallados pendientes por repasar.");
            return;
        }

        var reviewTopic = new PedagogicalTopic
        {
            Id = "review_failed",
            Title = "Repaso de Ejercicios Fallados",
            Level = _acc.CurrentProfile.CurrentLevel,
            CoreConceptExplanation = "Repasamos únicamente los retos donde tuviste errores para dominarlos.",
            CoreConceptSimplified = "Repasamos los ejercicios que fallaste.",
            Exercises = failed
        };

        _currentTopic = reviewTopic;
        Navigation.Navigate(typeof(GamePage), reviewTopic);
    }

    private void OpenGame(PedagogicalTopic topic)
    {
        _currentTopic = topic;
        Navigation.Navigate(typeof(GamePage), topic);
    }

    private void BackToLesson()
    {
        if (_currentTopic is null || _currentTopic.Id == "review_failed")
        {
            OpenMenu();
            return;
        }

        Navigation.Navigate(typeof(LessonPage), new LessonNavigationArgs(_currentTopic, 3));
    }

    private async void OnMissionCompleted(PedagogicalTopic topic, int earnedStars)
    {
        if (_missionDialogOpen || _isClosing)
            return;

        bool isReview = topic.Id == "review_failed";
        bool firstCompletion = false;
        if (!isReview)
        {
            firstCompletion = !_acc.CurrentProfile.CompletedLessonIds.Contains(topic.Id);
            if (firstCompletion)
            {
                _acc.CurrentProfile.CompletedLessonIds.Add(topic.Id);
            }

            // Calificación por lección persistente: se conserva la mejor racha de estrellas
            int previousBest = _acc.CurrentProfile.LessonStarRatings.GetValueOrDefault(topic.Id);
            _acc.CurrentProfile.LessonStarRatings[topic.Id] = Math.Max(previousBest, earnedStars);
            _acc.CurrentProfile.RecalculateStars();
        }

        _acc.SaveCurrentProfile();
        UpdateTopStatus();
        _acc.Audio.PlaySuccessChord();

        var nextTopic = isReview ? null : _curriculum.GetNextTopic(topic.Id, _acc.CurrentProfile);
        var textBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AppTextPrimaryBrush"];
        var secondaryBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AppTextSecondaryBrush"];
        var successBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AppSuccessBrush"];
        var onSuccessBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AppOnSuccessBrush"];
        var surfaceBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AppSurfaceBrush"];
        var backgroundBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AppBackgroundBrush"];
        var baseFontSize = (double)Application.Current.Resources["AppBaseFontSize"];
        var subHeaderFontSize = (double)Application.Current.Resources["AppSubHeaderFontSize"];
        var headerFontSize = (double)Application.Current.Resources["AppHeaderFontSize"];

        bool isCycleTransition = nextTopic is not null && nextTopic.Level != topic.Level;
        string currentLevelName = MenuPage.GetAcademicLevelName(topic.Level);
        string nextLevelName = isCycleTransition ? MenuPage.GetAcademicLevelName(nextTopic!.Level) : string.Empty;

        string congratulation;
        if (isCycleTransition)
        {
            congratulation = $"¡Felicitaciones extraordinarias! Has concluido exitosamente todos los retos de {currentLevelName}. ¡Estás listo para dar el gran paso hacia {nextLevelName}!";
        }
        else if (!string.IsNullOrWhiteSpace(topic.CongratulationMessage))
        {
            congratulation = topic.CongratulationMessage;
        }
        else
        {
            congratulation = "¡Excelente trabajo! Dominaste todos los principios de esta misión.";
        }

        bool canRepeat = !isReview && earnedStars < 3;
        string repeatOptionText = canRepeat ? ", Repetir misión" : string.Empty;
        string transition = isReview
            ? "Has completado tu repaso de ejercicios fallados. Presiona Enter o Escape para volver al menú."
            : nextTopic is not null
                ? isCycleTransition
                    ? $"¡Fin de etapa alcanzado! Usa Tab para elegir: Avanzar a {nextLevelName}{repeatOptionText} o Ver mapa, y presiona Enter en el botón elegido. Escape vuelve al mapa."
                    : $"Usa Tab para elegir: Siguiente misión{repeatOptionText} o Ver mapa, y presiona Enter en el botón elegido. Escape vuelve al mapa."
                : canRepeat
                    ? "¡Completaste todas las misiones de esta etapa! Usa Tab para elegir Repetir misión o Ver mapa, y presiona Enter en el botón elegido. Escape vuelve al mapa."
                    : "¡Completaste todas las misiones de esta etapa! Presiona Enter o Escape para volver al Mapa del Reino.";

        var titlePanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12
        };
        var trophyText = new TextBlock
        {
            Text = "🏆",
            FontSize = 40,
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetAccessibilityView(trophyText, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        titlePanel.Children.Add(trophyText);
        titlePanel.Children.Add(new TextBlock
        {
            Text = $"¡Misión Superada: {topic.Title}!",
            Foreground = successBrush,
            FontSize = headerFontSize,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        });

        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(new TextBlock
        {
            Text = $"Has completado: {topic.Title}",
            TextWrapping = TextWrapping.Wrap,
            Foreground = successBrush,
            FontSize = subHeaderFontSize,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold
        });
        content.Children.Add(new TextBlock
        {
            Text = congratulation,
            TextWrapping = TextWrapping.Wrap,
            Foreground = textBrush,
            FontSize = baseFontSize
        });
        int errorCount = Navigation.LastMissionErrorCount;
        string visualStarsSummary;
        string spokenStarsSummary;
        if (isReview)
        {
            int count = topic.Exercises.Count;
            visualStarsSummary = errorCount == 0
                ? $"Repaso completado sin errores ({count} {(count == 1 ? "ejercicio" : "ejercicios")})."
                : $"Repaso completado con {errorCount} {(errorCount == 1 ? "error" : "errores")}.";
            spokenStarsSummary = visualStarsSummary;
        }
        else
        {
            int bestStars = _acc.CurrentProfile.LessonStarRatings.GetValueOrDefault(topic.Id);
            visualStarsSummary = RewardService.FormatMissionStarsSummary(firstCompletion, earnedStars, bestStars, forSpeech: false, errorCount: errorCount);
            spokenStarsSummary = RewardService.FormatMissionStarsSummary(firstCompletion, earnedStars, bestStars, forSpeech: true, errorCount: errorCount);
        }

        content.Children.Add(new TextBlock
        {
            Text = visualStarsSummary,
            TextWrapping = TextWrapping.Wrap,
            Foreground = successBrush,
            FontSize = subHeaderFontSize,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold
        });

        if (nextTopic is not null)
        {
            content.Children.Add(new TextBlock
            {
                Text = $"Siguiente misión: {nextTopic.Title}",
                TextWrapping = TextWrapping.Wrap,
                Foreground = textBrush,
                FontSize = baseFontSize
            });
        }

        content.Children.Add(new TextBlock
        {
            Text = transition,
            TextWrapping = TextWrapping.Wrap,
            Foreground = secondaryBrush,
            FontSize = baseFontSize,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        });

        var card = new Border
        {
            Background = surfaceBrush,
            BorderBrush = successBrush,
            BorderThickness = new Thickness(4),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16),
            Child = content
        };
        AutomationProperties.SetLiveSetting(card, AutomationLiveSetting.Assertive);

        string spoken = isReview
            ? $"¡Repaso completado! {spokenStarsSummary} Presiona Enter o Escape para volver al menú."
            : nextTopic is not null
                ? isCycleTransition
                    ? $"¡Misión Superada! Has concluido con honores la etapa de {currentLevelName}. {spokenStarsSummary}. ¡Próxima gran aventura: {nextLevelName}! Usa Tab para elegir Avanzar a {nextLevelName}{repeatOptionText} o Ver mapa, y presiona Enter en el botón elegido. Escape vuelve al mapa."
                    : $"¡Misión Superada: {topic.Title}! {spokenStarsSummary}. Siguiente misión: {nextTopic.Title}. Usa Tab para elegir Siguiente misión{repeatOptionText} o Ver mapa, y presiona Enter en el botón elegido. Escape vuelve al mapa."
                : canRepeat
                    ? $"¡Misión Superada: {topic.Title}! {spokenStarsSummary}. Completaste todas las misiones de esta etapa. Usa Tab para elegir Repetir misión o Ver mapa, y presiona Enter en el botón elegido. Escape vuelve al mapa."
                    : $"¡Misión Superada: {topic.Title}! {spokenStarsSummary}. Completaste todas las misiones de esta etapa. Presiona Enter o Escape para volver al mapa.";
        _missionDialogMessage = spoken;

        void AnnounceInDialog()
        {
            string msg = _missionDialogMessage ?? string.Empty;
            if (string.IsNullOrWhiteSpace(msg))
                return;

            var cardPeer = FrameworkElementAutomationPeer.FromElement(card)
                           ?? FrameworkElementAutomationPeer.CreatePeerForElement(card);
            cardPeer?.RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted,
                AutomationNotificationProcessing.All,
                msg,
                "MathTutorDialog");

            if (_acc.IsInternalAudioEnabled && !_acc.Speech.IsExternalScreenReaderActive())
            {
                _acc.Speech.SpeakInternalOnly(msg, interruptPrevious: true);
            }
        }

        var dialog = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = titlePanel,
            Content = card,
            Background = backgroundBrush,
            BorderBrush = successBrush,
            BorderThickness = new Thickness(4),
            PrimaryButtonText = nextTopic is not null
                ? (isCycleTransition ? $"Avanzar a {nextLevelName}" : $"Siguiente: {nextTopic.Title}")
                : string.Empty,
            SecondaryButtonText = canRepeat ? "Repetir misión" : string.Empty,
            CloseButtonText = isReview ? "Volver al menú" : "Ver mapa",
            DefaultButton = ContentDialogButton.Close
        };
        AutomationProperties.SetName(dialog, isReview ? "Diálogo de Repaso Completado" : "Diálogo de Misión Completada");

        if (Application.Current.Resources["AccessibleActionButton"] is Style baseButtonStyle)
        {
            var primaryButtonStyle = new Style(typeof(Button)) { BasedOn = baseButtonStyle };
            primaryButtonStyle.Setters.Add(new Setter(Button.BackgroundProperty, successBrush));
            primaryButtonStyle.Setters.Add(new Setter(Button.ForegroundProperty, onSuccessBrush));
            primaryButtonStyle.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 64.0));
            primaryButtonStyle.Setters.Add(new Setter(Control.FontSizeProperty, subHeaderFontSize));
            dialog.PrimaryButtonStyle = primaryButtonStyle;

            var secondaryButtonStyle = new Style(typeof(Button)) { BasedOn = baseButtonStyle };
            secondaryButtonStyle.Setters.Add(new Setter(Button.BackgroundProperty, surfaceBrush));
            secondaryButtonStyle.Setters.Add(new Setter(Button.ForegroundProperty, textBrush));
            secondaryButtonStyle.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 54.0));
            dialog.SecondaryButtonStyle = secondaryButtonStyle;

            var closeButtonStyle = new Style(typeof(Button)) { BasedOn = baseButtonStyle };
            closeButtonStyle.Setters.Add(new Setter(Button.BackgroundProperty, surfaceBrush));
            closeButtonStyle.Setters.Add(new Setter(Button.ForegroundProperty, textBrush));
            closeButtonStyle.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 54.0));
            dialog.CloseButtonStyle = closeButtonStyle;
        }

        // El F1 del diálogo lo gestiona el acelerador global (OnHelpAccelerator)
        // consultando _missionDialogMessage, evitando la doble invocación.

        dialog.Opened += (_, _) => AccessibilityManager.ScheduleDeferredFocus(card, AnnounceInDialog, 120);

        // El acelerador de Escape global queda silenciado mientras este diálogo está abierto;
        // el propio diálogo gestiona Escape para cerrarse sin salir de la etapa actual.
        _missionDialogOpen = true;
        var result = await dialog.ShowAsync();
        _missionDialogOpen = false;
        _missionDialogMessage = null;

        if (_isClosing)
            return;

        if (isReview)
        {
            OpenMenu();
        }
        else if (result == ContentDialogResult.Secondary && canRepeat)
        {
            OpenTopicLesson(topic.Id);
        }
        else if (result == ContentDialogResult.Primary && nextTopic is not null)
        {
            OpenTopicLesson(nextTopic.Id);
        }
        else
        {
            OpenMap();
        }
    }

    private void OnThemeChanged()
    {
        if (_acc.Storage.Exists())
        {
            _acc.SaveCurrentProfile();
        }
        UpdateTopStatus();
        RefreshThemeResources();
    }

    private void OnFontSizeChanged()
    {
        if (_acc.Storage.Exists())
        {
            _acc.SaveCurrentProfile();
        }
        UpdateTopStatus();
        RefreshThemeResources();
    }

    private void RefreshThemeResources()
    {
        var target = _acc.CurrentProfile.Preferences.Theme == HighContrastTheme.HighContrastDark
            ? ElementTheme.Dark
            : ElementTheme.Light;

        if (RootGrid.RequestedTheme == target)
        {
            RootGrid.RequestedTheme = target == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
        }

        RootGrid.RequestedTheme = target;
    }

    private void Acc_AnnouncementMade(string message)
    {
        _lastSpokenMessage = message;
        TxtLiveAnnouncement.Text = message;
    }

    private void RaiseScreenReaderAnnouncement(string message, bool immediate)
    {
        if (string.IsNullOrWhiteSpace(message) || _isClosing)
            return;

        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Normal, () =>
        {
            if (_isClosing) return;

            var processing = immediate
                ? AutomationNotificationProcessing.ImportantMostRecent
                : AutomationNotificationProcessing.All;

            var peer = FrameworkElementAutomationPeer.FromElement(TxtLiveAnnouncement)
                       ?? FrameworkElementAutomationPeer.CreatePeerForElement(TxtLiveAnnouncement);

            peer?.RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted,
                processing,
                message,
                "MathTutor");
        });
    }

    private void UpdateTopStatus()
    {
        int stars = _acc.CurrentProfile.StarsTotal;
        TxtTopStars.Text = stars.ToString();
        AutomationProperties.SetName(TxtTopStars, stars == 1 ? "1 estrella" : $"{stars} estrellas");
    }

    private void RepeatActiveViewVoice()
    {
        if (RootFrame.Content is LessonPage lessonPage)
        {
            lessonPage.RepeatLessonVoice();
        }
        else if (RootFrame.Content is GamePage gamePage)
        {
            gamePage.RepeatExerciseInstruction();
        }
        else
        {
            _acc.Announce(_lastSpokenMessage, speak: true);
        }
    }

    private void OnHelpAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (_missionDialogOpen)
        {
            _acc.AnnounceAssertive(_missionDialogMessage ?? string.Empty);
            return;
        }

        RepeatActiveViewVoice();
    }

    private void OnSoundsAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        _acc.ToggleSpeech();
    }

    private void OnContrastAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        _acc.CycleTheme();
    }

    private void OnFontAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        _acc.CycleFontSize();
    }

    private bool HasContentDialogOpen()
    {
        if (RootGrid.XamlRoot is null)
            return false;

        foreach (var popup in Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(RootGrid.XamlRoot))
        {
            if (popup.Child is ContentDialog)
                return true;
        }
        return false;
    }

    private bool HasLightDismissPopupOpen()
    {
        if (RootGrid.XamlRoot is null)
            return false;

        foreach (var popup in Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(RootGrid.XamlRoot))
        {
            if (popup.IsLightDismissEnabled)
                return true;
        }
        return false;
    }

    private bool HasModalPopupOpen() => _missionDialogOpen || HasContentDialogOpen();

    private bool CanLeaveProfileWithoutSaving()
    {
        if (Navigation.CurrentPageType == typeof(ProfilePage) && !_acc.Storage.Exists())
        {
            _acc.AnnounceAssertive("Completa y guarda tu perfil primero para continuar.");
            return false;
        }
        return true;
    }

    private void OnProfileAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (HasModalPopupOpen())
            return;

        args.Handled = true;
        OpenProfile();
    }

    private void OnMapAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (HasModalPopupOpen())
            return;

        args.Handled = true;
        if (CanLeaveProfileWithoutSaving())
        {
            OpenMap();
        }
    }

    private void OnEscapeAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        // Un solo camino de salida: la página activa decide su propio Escape
        // (GamePage regresa a la lección, el diálogo de misión se cierra solo),
        // sin duplicar navegaciones ni interrumpir al lector de pantalla.
        if (_missionDialogOpen)
        {
            args.Handled = true;
            return;
        }

        // Dejar que ContentDialog, ComboBox o MenuFlyout abiertos procesen Escape por sí mismos
        // (sin bloquearse por ToolTips u otros popups no modales).
        if (HasContentDialogOpen() || HasLightDismissPopupOpen())
        {
            return;
        }

        if (Navigation.CurrentPageType == typeof(GamePage))
        {
            args.Handled = true;
            _acc.Audio.PlayNavigationClick();
            BackToLesson();
            return;
        }

        if (Navigation.CurrentPageType == typeof(MenuPage))
            return;

        args.Handled = true;
        if (CanLeaveProfileWithoutSaving())
        {
            OpenMenu();
        }
    }

    private void MenuItem_GotFocus(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(sender, e.OriginalSource))
        {
            _acc.Audio.PlayNavigationClick();
        }
    }

    private void BtnNavMenu_Click(object sender, RoutedEventArgs e)
    {
        if (!HasModalPopupOpen() && CanLeaveProfileWithoutSaving()) OpenMenu();
    }

    private void BtnNavMap_Click(object sender, RoutedEventArgs e)
    {
        if (!HasModalPopupOpen() && CanLeaveProfileWithoutSaving()) OpenMap();
    }

    private void BtnNavProfile_Click(object sender, RoutedEventArgs e)
    {
        if (!HasModalPopupOpen()) OpenProfile();
    }

    private void BtnToggleContrast_Click(object sender, RoutedEventArgs e) => _acc.CycleTheme();

    private void BtnToggleFont_Click(object sender, RoutedEventArgs e) => _acc.CycleFontSize();

    private void BtnToggleSpeech_Click(object sender, RoutedEventArgs e) => _acc.ToggleSpeech();

    private FrameworkElement? _lastFocusedSpeechElement;
    private long _lastFocusedSpeechTicks;

    private void RootGrid_GotFocus(object sender, RoutedEventArgs e)
    {
        if (!_acc.IsInternalAudioEnabled || _acc.Speech.IsExternalScreenReaderActive() || _acc.ShouldSuppressFocusSpeech)
            return;

        if (e.OriginalSource is not FrameworkElement fe)
            return;

        long now = Environment.TickCount64;
        if (ReferenceEquals(_lastFocusedSpeechElement, fe) && now - _lastFocusedSpeechTicks < 120)
            return;

        _lastFocusedSpeechElement = fe;
        _lastFocusedSpeechTicks = now;

        string spoken = ExtractAccessibleFocusLabel(fe);
        if (!string.IsNullOrWhiteSpace(spoken))
        {
            _acc.Speech.SpeakInternalOnly(spoken, interruptPrevious: true);
        }
    }

    private static string ExtractAccessibleFocusLabel(FrameworkElement fe)
    {
        string name = AutomationProperties.GetName(fe);
        if (string.IsNullOrWhiteSpace(name))
        {
            name = fe switch
            {
                CheckBox cb => cb.Content?.ToString() ?? string.Empty,
                Button btn => btn.Content?.ToString() ?? string.Empty,
                TextBox tb => tb.Header?.ToString() ?? tb.PlaceholderText ?? string.Empty,
                ComboBox cmb => cmb.Header?.ToString() ?? string.Empty,
                TextBlock txt => txt.Text,
                _ => string.Empty
            };
        }

        if (string.IsNullOrWhiteSpace(name))
            return string.Empty;

        return fe switch
        {
            CheckBox cb => $"{name}, {(cb.IsChecked == true ? "marcado" : "sin marcar")}",
            ComboBox cmb => cmb.SelectedItem is ComboBoxItem cbi && cbi.Content is not null
                ? $"Lista desplegable {name}, seleccionado: {cbi.Content}"
                : $"Lista desplegable: {name}",
            TextBox tb when tb.IsReadOnly => string.IsNullOrWhiteSpace(tb.Text)
                ? $"Texto de solo lectura: {name}"
                : $"{name}: {tb.Text}",
            TextBox => $"Campo de texto: {name}",
            _ => name
        };
    }

    private void BtnHelpVoice_Click(object sender, RoutedEventArgs e) => RepeatActiveViewVoice();
}
