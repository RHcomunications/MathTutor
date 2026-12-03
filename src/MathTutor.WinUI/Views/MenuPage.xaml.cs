using MathTutor.Core.Engine;
using MathTutor.Core.Models;
using MathTutor.Core.Services;
using MathTutor.WinUI.Services;
using MathTutor.WinUI.Navigation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Windows.System;

namespace MathTutor.WinUI.Views;

public class TopicDisplayItem
{
    public string TopicId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string LevelDescription { get; set; } = string.Empty;
    public string ConceptSnippet { get; set; } = string.Empty;
    public string PrinciplesSnippet { get; set; } = string.Empty;
    public string StatusBadgeText { get; set; } = string.Empty;
    public string ActionButtonLabel { get; set; } = "🚀 Entrar a Jugar";
    public string AccessibleButtonName { get; set; } = string.Empty;
    public string AccessibleActionName { get; set; } = string.Empty;
    public bool IsUnlocked { get; set; } = true;
}

public sealed partial class MenuPage : Page
{
    private static string? _lastSelectedTopicId;
    private static UserProfile? _lastSelectedProfile;
    private static string? _lastSelectedProfileName;

    private readonly AccessibilityManager _acc = AccessibilityManager.Instance;
    private readonly CurriculumService _curriculum = new();
    private readonly AdaptiveEngine _adaptive = new();
    private readonly RewardService _rewards = new();

    public MenuPage()
    {
        InitializeComponent();
        ItemsTopics.PreviewKeyDown += VerticalListNavigation.OnPreviewKeyDown;
        ItemsTopics.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(ItemsTopics_KeyDown), handledEventsToo: true);
        ItemsTopics.ContainerContentChanging += ItemsTopics_ContainerContentChanging;
        ItemsTopics.SelectionChanged += (_, _) =>
        {
            if (ItemsTopics.SelectedItem is TopicDisplayItem item)
            {
                _lastSelectedTopicId = item.TopicId;
            }
        };
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        var activeProfile = _acc.CurrentProfile;
        if (!ReferenceEquals(_lastSelectedProfile, activeProfile) ||
            !string.Equals(_lastSelectedProfileName, activeProfile.Name, StringComparison.Ordinal))
        {
            _lastSelectedTopicId = null;
            _lastSelectedProfile = activeProfile;
            _lastSelectedProfileName = activeProfile.Name;
        }
        RefreshData(announceWelcome: true);
    }

    public void RefreshData(bool announceWelcome = true)
    {
        var profile = _acc.CurrentProfile;

        var allowedLevels = profile.Disabilities.Count > 0
            ? AdaptiveEngine.GetAllowedLevelsForAge(profile.Age, profile.Disabilities)
            : AdaptiveEngine.GetAllowedLevelsForAge(profile.Age, profile.Disability);
        if (!allowedLevels.Contains(profile.CurrentLevel))
        {
            profile.CurrentLevel = AdaptiveEngine.GetRecommendedLevelForAge(profile.Age);
        }

        TxtWelcomeUser.Text = $"¡Hola, {profile.Name}! Elige tu aventura";
        TxtUserSummary.Text = $"Edad: {profile.Age} años | Nivel: {GetAcademicLevelName(profile.CurrentLevel)} | Condición: {GetDisabilitySummary(profile)}";
        TxtStarsCount.Text = profile.StarsTotal.ToString();
        TxtStreakCount.Text = profile.CurrentStreak.ToString();
        AutomationProperties.SetName(
            TxtStarsCount,
            profile.StarsTotal == 1 ? "1 estrella" : $"{profile.StarsTotal} estrellas");
        AutomationProperties.SetName(
            TxtStreakCount,
            AdaptiveEngine.FormatStreakLabel(profile.CurrentStreak));

        var allowedTopics = profile.Disabilities.Count > 0
            ? _curriculum.GetTopicsForAge(profile.Age, profile.Disabilities, profile.CompletedLessonIds)
            : _curriculum.GetTopicsForAge(profile.Age, profile.Disability, profile.CompletedLessonIds);

        var allowedTopicIds = allowedTopics.Select(t => t.Id).ToHashSet();
        var unlockedByTopicId = _rewards.GetRealmStations(profile, allowedTopicIds)
            .Where(s => allowedTopicIds.Contains(s.TopicId))
            .GroupBy(s => s.TopicId)
            .ToDictionary(g => g.Key, g => RewardService.IsStationUnlocked(g.First()));

        var displayList = new List<TopicDisplayItem>();

        foreach (var t in allowedTopics)
        {
            string concept = _adaptive.GetAdaptedConceptExplanation(t, profile);
            if (concept.Length > 140)
            {
                concept = concept.Substring(0, 137) + "...";
            }

            bool showPrinciples = AdaptiveEngine.GetLanguageRegister(profile) >= LanguageRegister.Standard;
            string principles = showPrinciples
                ? "Enseña: " + string.Join(" • ", t.PrinciplesAddressed.Take(3))
                : string.Empty;
            bool isCompleted = profile.CompletedLessonIds.Contains(t.Id);
            bool isCurrentLevel = t.Level == profile.CurrentLevel;
            bool isUnlocked = !unlockedByTopicId.TryGetValue(t.Id, out bool foundUnlocked) || foundUnlocked;

            int earnedStars = profile.LessonStarRatings.TryGetValue(t.Id, out int stars) ? stars : 0;
            string adaptedTitle = _adaptive.GetAdaptedTopicTitle(t, profile);

            string statusBadge;
            string btnLabel;
            string accessibleName;
            string accessibleAction;

            if (!isUnlocked)
            {
                statusBadge = "🔒 Misión por Desbloquear";
                btnLabel = "🔒 Bloqueada";
                accessibleName = $"Misión bloqueada: {adaptedTitle}. Etapa: {t.StageLabel}. Completa la misión anterior para desbloquearla";
                accessibleAction = $"Bloqueada: {adaptedTitle}";
            }
            else if (isCompleted)
            {
                statusBadge = earnedStars > 0
                    ? $"✅ ¡Misión Completada con Éxito! ({RewardService.FormatStarsCount(earnedStars)})"
                    : "✅ ¡Misión Completada con Éxito! (⭐)";
                btnLabel = "🔄 Volver a Jugar";
                string starsSpoken = earnedStars > 0
                    ? $" con {RewardService.FormatStarsCount(earnedStars).ToLowerInvariant()}"
                    : string.Empty;
                accessibleName = $"Misión completada{starsSpoken}: {adaptedTitle}. Etapa: {t.StageLabel}";
                accessibleAction = $"Volver a jugar: {adaptedTitle}. Etapa: {t.StageLabel}";
            }
            else
            {
                statusBadge = isCurrentLevel
                    ? "🎯 Recomendada para tu Grado Actual"
                    : "🧭 Misión Disponible para Explorar";
                btnLabel = "🚀 Entrar a Jugar";
                string cleanState = isCurrentLevel ? "Misión recomendada" : "Misión disponible";
                accessibleName = $"{cleanState}: {adaptedTitle}. Etapa: {t.StageLabel}";
                accessibleAction = $"Comenzar la misión: {adaptedTitle}. Etapa: {t.StageLabel}";
            }

            displayList.Add(new TopicDisplayItem
            {
                TopicId = t.Id,
                Title = adaptedTitle,
                LevelDescription = GetAcademicLevelName(t.Level),
                ConceptSnippet = concept,
                PrinciplesSnippet = principles,
                StatusBadgeText = statusBadge,
                ActionButtonLabel = btnLabel,
                AccessibleButtonName = accessibleName,
                AccessibleActionName = accessibleAction,
                IsUnlocked = isUnlocked
            });
        }

        ItemsTopics.ItemsSource = displayList;
        TxtEmptyMissions.Visibility = displayList.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        if (displayList.Count > 0)
        {
            // Recordar la misión que el alumno tenía seleccionada al regresar al menú,
            // en lugar de restablecer siempre la primera de la lista
            int restoreIndex = displayList.FindIndex(d => d.TopicId == _lastSelectedTopicId);
            ItemsTopics.SelectedIndex = restoreIndex >= 0 ? restoreIndex : 0;
        }

        int failedCount = profile.FailedExerciseIds.Count;
        BtnReviewFailed.Visibility = failedCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (failedCount > 0)
        {
            BtnReviewFailed.Content = $"🔁 Repasar fallados ({failedCount})";
            AutomationProperties.SetName(BtnReviewFailed, $"Repasar {failedCount} ejercicios fallados");
        }

        int completedCount = allowedTopics.Count(t => profile.CompletedLessonIds.Contains(t.Id));
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (!IsLoaded) return;
            FocusFirstMissionItem();

            if (!announceWelcome)
                return;

            _acc.Announce(
                $"Bienvenido a MathTutor, {profile.Name}. Menú de misiones para {GetAcademicLevelName(profile.CurrentLevel)}. " +
                $"Tienes {profile.StarsTotal} estrellas y {completedCount} de {allowedTopics.Count} misiones completadas. " +
                "Usa las flechas arriba y abajo para elegir misión y presiona Enter para comenzar.",
                speak: true,
                playTone: true);
        });
    }

    public void FocusInitialElement() => FocusFirstMissionItem();

    private void FocusFirstMissionItem()
    {
        if (ItemsTopics.Items.Count > 0)
        {
            if (ItemsTopics.SelectedIndex < 0)
            {
                ItemsTopics.SelectedIndex = 0;
            }

            ItemsTopics.ScrollIntoView(ItemsTopics.SelectedItem);
            ItemsTopics.UpdateLayout();

            if (ItemsTopics.ContainerFromIndex(ItemsTopics.SelectedIndex) is ListViewItem firstItem)
            {
                firstItem.Focus(FocusState.Programmatic);
                return;
            }
        }

        BtnOpenRealmMap.Focus(FocusState.Programmatic);
    }

    private void ItemsTopics_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.ItemContainer is ListViewItem container && args.Item is TopicDisplayItem item)
        {
            AutomationProperties.SetName(container, item.AccessibleButtonName);
            AutomationProperties.SetHelpText(container, "Presiona Enter o Espacio para comenzar.");
        }
    }

    private void ItemsTopics_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter && e.Key != VirtualKey.Space)
            return;

        if (XamlRoot is not null && FocusManager.GetFocusedElement(XamlRoot) is Button or ComboBox or CheckBox or TextBox)
            return;

        if (ItemsTopics.SelectedItem is TopicDisplayItem selected && !string.IsNullOrEmpty(selected.TopicId))
        {
            e.Handled = true;
            TryOpenTopic(selected);
        }
    }

    private void ItemsTopics_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded && ItemsTopics.SelectedItem is TopicDisplayItem)
        {
            _acc.Audio.PlayNavigationClick();
        }
    }

    private void BtnEnterTopic_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string topicId &&
            ItemsTopics.ItemsSource is IEnumerable<TopicDisplayItem> items)
        {
            var selected = items.FirstOrDefault(i => i.TopicId == topicId);
            if (selected is not null)
            {
                TryOpenTopic(selected);
                return;
            }

            _acc.Audio.PlayNavigationClick();
            App.Navigation.RequestTopic(topicId);
        }
    }

    private void TryOpenTopic(TopicDisplayItem item)
    {
        if (!item.IsUnlocked)
        {
            _acc.Audio.PlayErrorChord();
            _acc.AnnounceAssertive($"Misión bloqueada. Completa primero la misión anterior para desbloquear {item.Title}.");
            return;
        }

        _acc.Audio.PlayNavigationClick();
        App.Navigation.RequestTopic(item.TopicId);
    }

    private void BtnOpenRealmMap_Click(object sender, RoutedEventArgs e)
    {
        _acc.Audio.PlayNavigationClick();
        App.Navigation.RequestMap();
    }

    private void BtnReviewFailed_Click(object sender, RoutedEventArgs e)
    {
        _acc.Audio.PlayNavigationClick();
        App.Navigation.RequestReviewFailed();
    }

    internal static string GetAcademicLevelName(AcademicLevel level) =>
        PedagogicalTopic.GetStageLabel(level);

    private static string GetDisabilitySummary(UserProfile profile)
    {
        if (profile.Disabilities.Count > 0)
        {
            return string.Join(" + ", profile.Disabilities.Select(GetDisabilityName));
        }
        return GetDisabilityName(profile.Disability);
    }

    private static string GetDisabilityName(DisabilityType type) => type switch
    {
        DisabilityType.None => "Neurotípico",
        DisabilityType.Visual => "Visual",
        DisabilityType.Hearing => "Auditiva",
        DisabilityType.Motor => "Motriz",
        DisabilityType.Intellectual => "Intelectual",
        DisabilityType.Autism => "Autismo",
        DisabilityType.ADHD => "TDAH",
        DisabilityType.Neurodivergent => "Neurodivergente",
        _ => "Estándar"
    };
}
