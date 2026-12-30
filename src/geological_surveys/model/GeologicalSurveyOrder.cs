using System.Text.Json.Serialization;

namespace ChopChopMeow;

public enum GeologicalSurveyStatus { Pending, Published, Failed }

/// <summary>A paid survey and whether it is still pending, has published a report, or has failed.</summary>
public readonly record struct GeologicalSurveyOrder(int ZoneId, int OrderedDay, int Paid, GeologicalSurveyStatus Status = GeologicalSurveyStatus.Pending) {
    [JsonIgnore] public bool Published => Status == GeologicalSurveyStatus.Published;
    [JsonIgnore] public bool Failed => Status == GeologicalSurveyStatus.Failed;
}
