using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class InspectionDto : DtoBase
{
    public bool Found { get; set; } public string Message { get; set; }
    public string InspectorName { get; set; } public string InspectionDate { get; set; }
    public int CheckpointsPassed { get; set; } public int TotalCheckpoints { get; set; }
    public double ScorePercent { get; set; } public string Result { get; set; }
    public string ReportNotes { get; set; } public string Checklist { get; set; }
    public string DetailText => !Found
        ? (Message ?? "No inspection report yet.")
        : "Score: " + ScorePercent + "% (" + CheckpointsPassed + "/" + TotalCheckpoints +
          " checkpoints)  |  Result: " + Result + "\nInspector: " + InspectorName +
          (string.IsNullOrWhiteSpace(Checklist) ? "" : "\nChecklist: " + Checklist) +
          "\n" + ReportNotes;
}
