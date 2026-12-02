using System.Collections.Generic;

namespace MathTutor.Core.Models;

/// <summary>
/// Tipo de actividad o mecánica lúdica del ejercicio.
/// </summary>
public enum GamePlayType
{
    InteractiveCounting,      // Conteo interactivo paso a paso con sonidos ascendentes y confirmación de cardinalidad
    OrderSequence,            // Camino de piedras: completar la secuencia en orden estable
    Comparison,               // Balanza mágica: más que, menos que, igual que
    AdditionCombine,          // Juntar elementos en la cesta mágica y descubrir la suma
    CommutativePropertyDemo,  // Los gemelos traviesos: intercambiar el orden y ver que da lo mismo (a+b = b+a)
    AssociativePropertyDemo,  // Vagones de tren: agrupar de diferentes maneras ((a+b)+c = a+(b+c))
    ZeroNeutralProperty,      // La nube transparente: sumar o restar cero no cambia nada (a+0 = a)
    SubtractionTakeAway,      // Quitar estrellas o despedir amiguitos y contar los que quedan
    InverseRelation,          // Deshacer el camino: si 3+2=5, entonces 5-2=3
    PatternAndLoopSeed,       // Semilla a programación: repetir patrones y saltos idénticos
    MultiplicationArray,      // Matrices rectangulares de filas x columnas y grupos iguales
    DivisionFairSharing,      // Reparto equitativo entre amigos sin que sobre nada
    FractionParts,            // Fracción como parte de un todo: numerador (partes tomadas) y denominador (total de partes)
    FractionEquivalence,      // Fracciones equivalentes (1/2 = 2/4)
    MultiplicationDistributive, // Descomposición aditiva y propiedad distributiva: (20 + 4) x 3 = 60 + 12
    MixedFractions,           // Fracciones impropias y números mixtos (ej. 1 1/2 = 3/2)
    DecimalsMoney,            // Decimales cotidianos: décimos y centésimos con monedas
    PowersAndExponentGrowth,  // Potencias iniciales y crecimiento exponencial (2^1, 2^2, 2^3)
    DirectProportion,         // Proporcionalidad directa y regla de tres (a/b = c/d)
    AlgebraicBalance,         // Balanza de incógnitas y ecuaciones lineales simples (x + a = b)
    SquareRootPerfect,        // Raíz cuadrada de cuadrados perfectos (lado de un área cuadrada)
    GeometryAnglesClassification, // Clasificación y medición de ángulos (recto 90°, agudo <90°, obtuso >90°, llano 180°)
    GeometryArea2D,               // Cálculo de áreas de figuras bidimensionales (cuadrículas, rectángulos y triángulos)
    GeometryVolume3D,             // Cálculo de volumen en cuerpos tridimensionales (cubos y prismas en unidades cúbicas)
    GeometryPerimeter,            // Cálculo de perímetro sumando los lados exteriores de polígonos
    TimeClockReading,             // Lectura del reloj analógico y digital: horas, medias horas y minutos
    MoneyCurrencyCounting,        // Conteo de monedas y billetes para compras cotidianas y cambio
    MeasurementRulerLength,       // Medición con regla métrica graduada desde el cero en centímetros
    DivisionWithRemainder,        // División no exacta con cociente y residuo (D = d · q + r)
    FractionsNumberLine,          // Ubicación y comparación de fracciones propias e impropias en la recta numérica
    DataBarChartsAndTables,       // Lectura e interpretación de tablas de frecuencia y gráficas de barras
    StatisticsCentralTendency,

    // --- FASE 3: Geometría de Curvas y Aritmética Pre-Álgebra ---
    CircleGeometryPi,
    FactorsMcmMcd,
    NegativeRationalNumbers,

    // --- FASE 4: Álgebra y Geometría Euclidiana de Secundaria ---
    AlgebraFactoring,
    ParallelLinesAngles,
    ProbabilityCompoundEvents,

    // --- FASE 5: Bachillerato y Pre-Cálculo Avanzado ---
    ConicsParabolaEllipse,
    CalculusLimits,
    CalculusDerivativeRules,
    CartesianCoordinates,     // Coordenadas cartesianas en el plano (X, Y)
    SignedNumbersAddition,    // Números enteros con signo (positivos y negativos, deudas y saldo)
    OrderOfOperationsPEMDAS,  // Jerarquía de operaciones y signos de agrupación (PEMDAS)
    LinearEquationAXB,        // Ecuaciones lineales de la forma ax + b = c
    PercentageCalculation,    // Cálculo de porcentajes y descuentos en la tiendita
    ExponentLaws,             // Leyes de los exponentes (producto de potencias, potencia de potencia, a^0=1)
    PolynomialLikeTerms,      // Reducción de términos semejantes y polinomios
    LinearSystem2x2,          // Sistemas de dos ecuaciones lineales con dos incógnitas (2x2)
    PythagoreanTheorem,       // Teorema de Pitágoras (a^2 + b^2 = c^2 en triángulos rectángulos y rampas)
    QuadraticEquations,       // Ecuaciones cuadráticas (ax² + c = 0 y ax² + bx + c = 0, fórmula general)
    TriangleSimilarityThales, // Semejanza de triángulos y Teorema de Tales (sombras y proporciones)
    TrigonometricRatios,      // Razones trigonométricas básicas (seno, coseno, tangente en triángulo rectángulo)
    QuadraticFunctionCurve,   // Funciones cuadráticas y parábolas (y = ax², vértice y trayectoria)
    AnalyticDistance2D,       // Distancia entre dos puntos en el plano cartesiano d = √((x2-x1)² + (y2-y1)²)
    LineSlopeM,               // Pendiente de la recta m = (y2 - y1) / (x2 - x1) e inclinación
    LinearEquationYMXB,       // Ecuación de la recta en forma pendiente-ordenada al origen: y = mx + b
    ConicCircleRadius,        // Ecuación de la circunferencia x² + y² = r² y radio de proximidad
    SineWaveContinuous,       // Ondas senoidales y armónicas y = A · sen(x) aplicadas al sonido
    LogarithmBinary,          // Logaritmos en base 2 log₂(n) y complejidad de búsqueda binaria
    CalculusDerivativeRate,   // Cálculo diferencial: derivada y razón de cambio instantánea f'(x)
    CalculusIntegralArea,     // Cálculo integral: acumulación y área bajo la curva ∫f(x)dx
    ProbabilityAndStats,      // Probabilidad clásica y estadística descriptiva (media aritmética y casos favorables)
    ProgrammingVariablesState, // Programación 1: Variables, asignación y actualización de estado (x = x + a - b)
    ProgrammingConditionalsIfElse, // Programación 1: Condicionales SI / SI NO (if / else) y toma de decisiones
    ProgrammingBooleanLogic,  // Programación 1: Lógica booleana y compuertas lógicas (AND, OR, NOT)
    ProgrammingLoopsForWhile, // Programación 2: Ciclos PARA / MIENTRAS (for / while) y acumuladores
    ProgrammingArraysZeroIndex, // Programación 2: Arreglos (Arrays), listas e indexación desde cero [0, 1, 2...]
    ProgrammingFunctionsReturn, // Programación 2: Funciones modulares, parámetros de entrada y retorno (return)
    ProgrammingAlgorithmsSearch, // Programación 3: Algoritmos paso a paso de búsqueda y valor máximo/mínimo
    ProgrammingGameCoordinates2D, // Programación 3: Física y coordenadas 2D en videojuegos accesibles (x = x + v·t)
    ProgrammingAssistiveAIData // Programación 3: IA asistiva, promedio de sensores y clasificación inteligente
}

/// <summary>
/// Familia tímbrica usada para reforzar patrones, instrumentos y comparaciones.
/// </summary>
public enum ManipulableSoundKind
{
    Tone,
    Bell,
    Drum,
    Flute,
    Clap
}

/// <summary>
/// Representa un objeto concreto contable o manipulable en el minijuego.
/// Proporciona accesibilidad multimodal: imagen/icono, etiqueta de texto, color y nota musical.
/// </summary>
public class ManipulableItem
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = "Objeto";
    public string EmojiSymbol { get; set; } = "⭐";
    public string AccessibleDescription { get; set; } = "Una estrella brillante";
    public int OrderIndex { get; set; } = 1;
    public bool IsCounted { get; set; } = false;
    public int MusicalPitchHz { get; set; } = 440; // Frecuencia para retroalimentación sonora
    public ManipulableSoundKind SoundKind { get; set; } = ManipulableSoundKind.Tone;
}

/// <summary>
/// Opción de respuesta accesible con retroalimentación inmediata formativa.
/// </summary>
public class ExerciseOption
{
    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public int Value { get; set; }
    public bool IsCorrect { get; set; }
    public string SpeechFeedback { get; set; } = string.Empty;
    public string AccessibleDescription { get; set; } = string.Empty;
    public string AccessibleKeyShortcut { get; set; } = string.Empty; // Ej. "1", "2", "3"
}

/// <summary>
/// Reto o ejercicio matemático adaptativo.
/// </summary>
public class Exercise
{
    public string Id { get; set; } = string.Empty;
    public int? GenerationSeed { get; set; }
    public string Title { get; set; } = string.Empty;
    public GamePlayType GameType { get; set; }

    // Enunciados adaptativos
    public string StandardInstruction { get; set; } = string.Empty;
    public string SimplifiedInstruction { get; set; } = string.Empty;
    public string ScreenReaderDescription { get; set; } = string.Empty;

    // Elementos concretos del juego
    public List<ManipulableItem> ItemsGroupA { get; set; } = new();
    public List<ManipulableItem> ItemsGroupB { get; set; } = new();

    // Opciones de respuesta
    public List<ExerciseOption> Options { get; set; } = new();

    // Pistas escalonadas
    public string FirstHint { get; set; } = string.Empty;
    public string SecondHintDetailed { get; set; } = string.Empty;
    public string ExplanationOfSuccess { get; set; } = string.Empty;

    // Variantes para los primeros años (3 a 8 años), sin tecnicismos
    public string SimplifiedFirstHint { get; set; } = string.Empty;
    public string SimplifiedSecondHint { get; set; } = string.Empty;
    public string SimplifiedExplanationOfSuccess { get; set; } = string.Empty;

    // Metadatos pedagógicos
    public int ExpectedResult { get; set; }
    public int TargetAgeMin { get; set; } = 3;
    public int TargetAgeMax { get; set; } = 8;
    public AcademicLevel Level { get; set; } = AcademicLevel.Kindergarten;
}
