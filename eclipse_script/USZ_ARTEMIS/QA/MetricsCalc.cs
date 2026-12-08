using System.Linq;
using USZ_ARTEMIS.Core.QA;
using VMS.TPS.Common.Model.API;

namespace USZ_ARTEMIS.QA
{
    internal static class MetricsCalc
    {
        public static double GetMeanMlcOpening(Beam beam)
        {
            return MeanMlcOpening.Calculate(
                beam.ControlPoints.Select(controlPoint => controlPoint.LeafPositions));
        }
    }
}
