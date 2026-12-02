using System.Collections.Generic;

namespace MathTutor.Core.Models;

/// <summary>
/// Módulo o lección pedagógica que combina una narrativa lúdica,
/// explicación conceptual clara y minijuegos con retos adaptativos.
/// </summary>
public class PedagogicalTopic
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public AcademicLevel Level { get; set; }
    public int TargetAgeMin { get; set; } = 3;
    public int TargetAgeMax { get; set; } = 18;
    public string CharacterName { get; set; } = "Cosmo el Búho Sabio";
    
    // Narrativa y explicación
    public string NarrativeIntro { get; set; } = string.Empty;
    public string NarrativeIntroSimplified { get; set; } = string.Empty;
    public string CoreConceptExplanation { get; set; } = string.Empty;
    public string CoreConceptSimplified { get; set; } = string.Empty;

    // Principios matemáticos que enseña
    public List<string> PrinciplesAddressed { get; set; } = new();

    // Ejercicios y minijuegos correspondientes
    public List<Exercise> Exercises { get; set; } = new();

    // Resumen de cierre significativo
    public string CongratulationMessage { get; set; } = string.Empty;

    public string StageLabel => GetStageLabel(Level);

    public static string GetStageLabel(AcademicLevel level) => level switch
    {
        AcademicLevel.Kindergarten => "Jardín de Niños (3 a 5 años)",
        AcademicLevel.EarlyElementary => "Primaria Baja (1º y 2º - 6 a 8 años)",
        AcademicLevel.MiddleElementary => "Primaria Media (3º y 4º - 9 a 10 años)",
        AcademicLevel.UpperElementary => "Primaria Alta (5º y 6º - 11 a 12 años)",
        AcademicLevel.SecondaryFirstGrade => "1º de Secundaria (12 a 13 años)",
        AcademicLevel.SecondarySecondGrade => "2º de Secundaria (13 a 14 años)",
        AcademicLevel.SecondaryThirdGrade => "3º de Secundaria (14 a 15 años)",
        AcademicLevel.HighSchoolFirstGrade => "1º de Preparatoria / Bachillerato (15 a 16 años)",
        AcademicLevel.HighSchoolSecondGrade => "2º de Preparatoria / Bachillerato (16 a 17 años)",
        AcademicLevel.HighSchoolThirdGrade => "3º de Preparatoria / Bachillerato (17 a 18 años)",
        AcademicLevel.ProgrammingFoundations => "Fundamentos de Programación y Algoritmos",
        _ => "General"
    };

    public PedagogicalTopic CloneWithExercises(List<Exercise> exercises) => new()
    {
        Id = Id,
        Title = Title,
        Level = Level,
        TargetAgeMin = TargetAgeMin,
        TargetAgeMax = TargetAgeMax,
        CharacterName = CharacterName,
        NarrativeIntro = NarrativeIntro,
        NarrativeIntroSimplified = NarrativeIntroSimplified,
        CoreConceptExplanation = CoreConceptExplanation,
        CoreConceptSimplified = CoreConceptSimplified,
        PrinciplesAddressed = new List<string>(PrinciplesAddressed),
        Exercises = exercises,
        CongratulationMessage = CongratulationMessage
    };
}
