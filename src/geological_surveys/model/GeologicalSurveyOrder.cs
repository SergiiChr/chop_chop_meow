namespace ChopChopMeow;

/// <summary>The paid survey the settlement is waiting for, or its published report if the visit succeeded.</summary>
public readonly record struct GeologicalSurveyOrder(int ZoneId, int OrderedDay, int Paid, bool Published = false);
