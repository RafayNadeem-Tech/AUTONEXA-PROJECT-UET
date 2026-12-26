using System;
using AutoNexaBackend.Enums;
using AutoNexaBackend.Models.Vehicles;
// Inspection: report for a used car before it is shown to buyers.
namespace AutoNexaBackend.Models.Others
{
    public class Inspection
    {
        // 1) Fields
        private int inspectionId;
        private int usedCarId;
        private string inspectorName;
        private DateTime inspectionDate;
        private int checkpointsPassed;
        private int totalCheckpoints;
        private InspectionResult result;
        private string reportNotes;

        // 2) Properties
        public int InspectionId { get { return inspectionId; } set { inspectionId = value; } }
        public int UsedCarId { get { return usedCarId; } set { usedCarId = value; } }
        public string InspectorName { get { return inspectorName; } set { inspectorName = value; } }
        public DateTime InspectionDate { get { return inspectionDate; } set { inspectionDate = value; } }
        public int CheckpointsPassed { get { return checkpointsPassed; } set { checkpointsPassed = value; } }
        public int TotalCheckpoints { get { return totalCheckpoints; } set { totalCheckpoints = value; } }
        public InspectionResult Result { get { return result; } set { result = value; } }
        public string ReportNotes { get { return reportNotes; } set { reportNotes = value; } }

        // 3) Constructors
        public Inspection()
        { inspectorName = ""; reportNotes = ""; inspectionDate = DateTime.Now; totalCheckpoints = 200; }
        public Inspection(int inspectionId, int usedCarId, string inspectorName, int totalCheckpoints)
        {
            this.inspectionId = inspectionId; this.usedCarId = usedCarId;
            this.inspectorName = inspectorName; this.totalCheckpoints = totalCheckpoints;
            inspectionDate = DateTime.Now; reportNotes = "";
        }

        // 4) Methods
        public void ConductInspection(int checkpointsPassed, string notes)
        {
            this.checkpointsPassed = checkpointsPassed; reportNotes = notes;
            double ratio = totalCheckpoints == 0 ? 0 : (double)checkpointsPassed / totalCheckpoints;
            result = ratio >= 0.9 ? InspectionResult.Pass
                   : ratio >= 0.7 ? InspectionResult.Conditional : InspectionResult.Fail;
        }
        public void ConductInspection(UsedCar car, int checkpointsPassed, string notes)
        {
            ConductInspection(checkpointsPassed, notes);
            // UsedCar expects "Passed" / "Failed" / "Conditional" (design words),
            // not the enum names "Pass" / "Fail".
            if (car != null)
                car.UpdateInspectionStatus(
                    result == InspectionResult.Pass ? "Passed"
                    : result == InspectionResult.Fail ? "Failed" : "Conditional");
        }
        public bool IsPassed() { return result == InspectionResult.Pass; }
        public string GenerateReport()
        {
            return "Inspection by " + inspectorName + ": " + checkpointsPassed + "/"
                 + totalCheckpoints + " checkpoints, result " + result + ". " + reportNotes;
        }
    }
}
