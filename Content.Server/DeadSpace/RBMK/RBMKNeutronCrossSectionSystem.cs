using Content.Shared.DeadSpace.RBMK;
using Content.Shared.DeadSpace.RBMK.Prototypes;

namespace Content.Server.DeadSpace.RBMK;

public sealed class RBMKNeutronCrossSectionSystem : EntitySystem
{
    private const double AvogadroConstant = 6.02214076e23;
    private const double BarnToSquareCentimeter = 1e-24;
    private const double FractionTolerance = 1e-6;

    public bool TryCalculate(
        EntityUid cellUid,
        out RBMKNeutronMacroscopicCrossSections result)
    {
        result = default;

        if (!TryComp<RBMKNeutronMaterialComponent>(
                cellUid,
                out var materialComponent))
        {
            return false;
        }

        var material = ProtoMan.Index(materialComponent.Material);

        if (!IsValidMaterial(material))
            return false;

        var averageMolarMass = 0.0;

        foreach (var (nuclideId, fraction) in material.Nuclides)
        {
            var nuclide = ProtoMan.Index(nuclideId);
            averageMolarMass += fraction * nuclide.AtomicMass;
        }

        if (!double.IsFinite(averageMolarMass) || averageMolarMass <= 0.0)
            return false;

        var totalAtomicDensity =
            material.MassDensity * AvogadroConstant / averageMolarMass;

        var fastCapture = 0.0;
        var fastFission = 0.0;
        var fastScattering = 0.0;
        var fastToThermal = 0.0;
        var fastNeutronProduction = 0.0;

        var thermalCapture = 0.0;
        var thermalFission = 0.0;
        var thermalScattering = 0.0;
        var thermalNeutronProduction = 0.0;

        foreach (var (nuclideId, fraction) in material.Nuclides)
        {
            var nuclide = ProtoMan.Index(nuclideId);
            var atomicDensity = totalAtomicDensity * fraction;

            fastCapture += atomicDensity * nuclide.Fast.Capture;
            fastFission += atomicDensity * nuclide.Fast.Fission;
            fastScattering += atomicDensity * nuclide.Fast.Scattering;
            fastToThermal += atomicDensity * nuclide.FastToThermal;

            fastNeutronProduction +=
                atomicDensity *
                nuclide.Fast.Fission *
                nuclide.Fast.NuBar;

            thermalCapture += atomicDensity * nuclide.Thermal.Capture;
            thermalFission += atomicDensity * nuclide.Thermal.Fission;
            thermalScattering += atomicDensity * nuclide.Thermal.Scattering;

            thermalNeutronProduction +=
                atomicDensity *
                nuclide.Thermal.Fission *
                nuclide.Thermal.NuBar;
        }

        result = new RBMKNeutronMacroscopicCrossSections(
            fastCapture * BarnToSquareCentimeter,
            fastFission * BarnToSquareCentimeter,
            fastScattering * BarnToSquareCentimeter,
            fastToThermal * BarnToSquareCentimeter,
            fastNeutronProduction * BarnToSquareCentimeter,
            thermalCapture * BarnToSquareCentimeter,
            thermalFission * BarnToSquareCentimeter,
            thermalScattering * BarnToSquareCentimeter,
            thermalNeutronProduction * BarnToSquareCentimeter);

        return true;
    }

    private bool IsValidMaterial(RBMKNeutronMaterialPrototype material)
    {
        if (!double.IsFinite(material.MassDensity) ||
            material.MassDensity <= 0.0 ||
            material.Nuclides.Count == 0)
        {
            return false;
        }

        var fractionSum = 0.0;

        foreach (var (nuclideId, fraction) in material.Nuclides)
        {
            if (!double.IsFinite(fraction) || fraction < 0.0)
                return false;

            var nuclide = ProtoMan.Index(nuclideId);

            if (!double.IsFinite(nuclide.AtomicMass) || nuclide.AtomicMass <= 0.0)
                return false;

            if (!IsValidGroup(nuclide.Fast) ||
                !IsValidGroup(nuclide.Thermal) ||
                !double.IsFinite(nuclide.FastToThermal) ||
                nuclide.FastToThermal < 0.0)
            {
                return false;
            }

            fractionSum += fraction;
        }

        return double.IsFinite(fractionSum) &&
               Math.Abs(fractionSum - 1.0) <= FractionTolerance;
    }

    private bool IsValidGroup(RBMKNeutronGroupCrossSections group)
    {
        return IsValidCrossSection(group.Capture) &&
               IsValidCrossSection(group.Fission) &&
               IsValidCrossSection(group.Scattering) &&
               double.IsFinite(group.NuBar) &&
               group.NuBar >= 0.0;
    }

    private bool IsValidCrossSection(double value)
    {
        return double.IsFinite(value) && value >= 0.0;
    }
}