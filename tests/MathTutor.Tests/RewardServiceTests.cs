using System.Linq;
using MathTutor.Core.Engine;
using MathTutor.Core.Models;
using MathTutor.Core.Services;
using Xunit;

namespace MathTutor.Tests;

public class RewardServiceTests
{
    private readonly RewardService _rewards = new();

    [Fact]
    public void GetAllBadges_LocksAndUnlocksAppropriately()
    {
        var profile = new UserProfile();
        var initialBadges = _rewards.GetAllBadges(profile);
        Assert.All(initialBadges, b => Assert.False(b.IsUnlocked));

        // Completar lección de conteo con 1 estrella no debe desbloquear la insignia de 3 estrellas
        profile.CompletedLessonIds.Add("kinder_counting_01");
        profile.LessonStarRatings["kinder_counting_01"] = 1;
        profile.StarsTotal = 15;

        var partialBadges = _rewards.GetAllBadges(profile);
        Assert.False(partialBadges.First(b => b.Id == "badge_counting").IsUnlocked);

        // Al alcanzar las 3 estrellas requeridas, la insignia de tema se desbloquea
        profile.LessonStarRatings["kinder_counting_01"] = 3;

        var updatedBadges = _rewards.GetAllBadges(profile);
        var countingBadge = updatedBadges.First(b => b.Id == "badge_counting");
        var starBadge = updatedBadges.First(b => b.Id == "badge_star_collector");
        var additionBadge = updatedBadges.First(b => b.Id == "badge_addition");

        Assert.True(countingBadge.IsUnlocked);
        Assert.True(starBadge.IsUnlocked);
        Assert.False(additionBadge.IsUnlocked);
    }

    [Fact]
    public void GetRealmStations_OrdersAndFlagsStationsCorrectly()
    {
        var profile = new UserProfile();
        profile.CompletedLessonIds.Add("kinder_counting_01");

        var stations = _rewards.GetRealmStations(profile);
        Assert.Equal(74, stations.Count);
        Assert.Equal(stations.Count, stations.Select(s => s.Id).Distinct().Count());
        Assert.All(stations, s => Assert.Equal(s.OrderIndex, stations.IndexOf(s) + 1));

        Assert.Equal("station_1", stations[0].Id);
        Assert.True(stations[0].IsCompleted);
        Assert.False(stations[0].IsCurrentStation);

        // El siguiente tema de jardín queda como estación activa.
        Assert.Equal("station_kinder_shapes", stations[1].Id);
        Assert.Equal("kinder_shapes_01", stations[1].TopicId);
        Assert.False(stations[1].IsCompleted);
        Assert.True(stations[1].IsCurrentStation);

        // Las estaciones de primaria y secundaria conservan su tema asociado.
        Assert.Equal("elem_addition_01", stations.First(s => s.TopicId == "elem_addition_01").TopicId);
        Assert.Equal("sec_quadratic_functions_01", stations.First(s => s.TopicId == "sec_quadratic_functions_01").TopicId);
        Assert.Equal("prog_assistive_ai_data_01", stations[^1].TopicId);
    }

    [Fact]
    public void GetRealmStations_WithAllowedTopics_FlagsCurrentWithinAllowedRange()
    {
        var curriculum = new CurriculumService();
        var profile = new UserProfile { Age = 4 };
        var allowedTopicIds = curriculum.GetTopicsForAge(4)
            .Select(t => t.Id)
            .ToHashSet();

        foreach (var topicId in allowedTopicIds)
        {
            profile.CompletedLessonIds.Add(topicId);
        }

        var stations = _rewards.GetRealmStations(profile, allowedTopicIds);
        var currentStations = stations.Where(s => s.IsCurrentStation).ToList();

        Assert.Single(currentStations);
        Assert.Contains(currentStations[0].TopicId, allowedTopicIds);
    }

    [Fact]
    public void GetRealmStations_UsesRealLessonStarRatings()
    {
        var profile = new UserProfile();
        profile.CompletedLessonIds.Add("kinder_counting_01");
        profile.CompletedLessonIds.Add("kinder_shapes_01");
        profile.LessonStarRatings["kinder_counting_01"] = 2;

        var stations = _rewards.GetRealmStations(profile);

        // Calificación real guardada: 2 estrellas (no 3 por defecto).
        Assert.Equal(2, stations.First(s => s.TopicId == "kinder_counting_01").StarsEarned);
        // Perfil antiguo sin calificación: se premia el completado con 1.
        Assert.Equal(1, stations.First(s => s.TopicId == "kinder_shapes_01").StarsEarned);
    }

    [Fact]
    public void KindergartenStations_UseMissionTitles()
    {
        var curriculum = new CurriculumService();
        var profile = new UserProfile { Age = 4 };
        var stations = _rewards.GetRealmStations(profile);

        foreach (var topic in curriculum.GetTopicsForAge(4))
        {
            var station = stations.Single(s => s.TopicId == topic.Id);
            Assert.Equal(topic.Title, station.Name);
        }
    }

    [Fact]
    public void FormatStationCompletedStatus_ReflectsActualStarsEarned()
    {
        var profile = new UserProfile();
        profile.CompletedLessonIds.Add("kinder_counting_01");
        profile.LessonStarRatings["kinder_counting_01"] = 1;

        var station = _rewards.GetRealmStations(profile).First(s => s.TopicId == "kinder_counting_01");
        string status = RewardService.FormatStationCompletedStatus(station.StarsEarned);

        Assert.Equal(1, station.StarsEarned);
        Assert.Contains("(1 Estrella)", status);
        Assert.DoesNotContain("3 Estrellas", status);
        Assert.Contains("(2 Estrellas)", RewardService.FormatStationCompletedStatus(2));
    }

    [Fact]
    public void IsStationUnlocked_ReturnsFalseForLockedStations()
    {
        var profile = new UserProfile();
        var stations = _rewards.GetRealmStations(profile);

        Assert.True(RewardService.IsStationUnlocked(stations[0]));
        Assert.False(RewardService.IsStationUnlocked(stations[1]));
        Assert.False(RewardService.IsStationUnlocked(stations[2]));
    }

    [Fact]
    public void FormatStreakLabel_ReflectsConsecutiveCorrectAnswers()
    {
        Assert.Equal("0 aciertos seguidos", AdaptiveEngine.FormatStreakLabel(0));
        Assert.Equal("1 acierto seguido", AdaptiveEngine.FormatStreakLabel(1));
        Assert.Equal("5 aciertos seguidos", AdaptiveEngine.FormatStreakLabel(5));
    }

    [Fact]
    public void FormatMissionStarsSummary_DistinguishesFirstCompletionFromReplay()
    {
        Assert.Equal("Ganaste 2 de 3 estrellas", RewardService.FormatMissionStarsSummary(true, 2, 2, forSpeech: true));
        Assert.Equal("Ganaste 1 de 3 estrellas con 2 errores. Tu mejor calificación es 3 de 3 estrellas", RewardService.FormatMissionStarsSummary(false, 1, 3, forSpeech: true, errorCount: 2));
        Assert.Equal("Ganaste 1 de 3 estrellas sin errores. Mejor calificación: 3 de 3 estrellas", RewardService.FormatMissionStarsSummary(false, 1, 3, forSpeech: false, errorCount: 0));
    }

    [Theory]
    [InlineData(RegionalContext.Colombia, "monedas")]
    [InlineData(RegionalContext.Chile, "monedas")]
    [InlineData(RegionalContext.Argentina, "billetes")]
    public void GetRealmStations_DecimalsStation_AdaptsTitleAndCurrencyFormForNonFractionCountries(RegionalContext region, string expectedUnit)
    {
        var profile = new UserProfile { Region = region };
        var station = _rewards.GetRealmStations(profile).First(s => s.Id == "station_9");

        Assert.Equal("El Mercado: Números Decimales y Dinero", station.Name);
        Assert.DoesNotContain("Centavos", station.Name, System.StringComparison.OrdinalIgnoreCase);
        Assert.Contains(expectedUnit, station.Description);
    }

    [Theory]
    [InlineData(RegionalContext.Mexico)]
    [InlineData(RegionalContext.Peru)]
    public void GetRealmStations_DecimalsStation_KeepsCentavosForFractionCountries(RegionalContext region)
    {
        var profile = new UserProfile { Region = region };
        var station = _rewards.GetRealmStations(profile).First(s => s.Id == "station_9");

        Assert.Equal("El Mercado de los Centavos", station.Name);
    }
}
