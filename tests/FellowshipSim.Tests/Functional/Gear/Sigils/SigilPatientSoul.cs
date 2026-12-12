using FellowshipSim.Core.Customization.Sigils;

namespace FellowshipSim.Tests.Functional;

public class SigilPatientSoul
{
    [Theory]
    [InlineData("Rime", 1, 12)]
    [InlineData("Rime", 2, 22)]
    [InlineData("Rime", 3, 32)]
    [InlineData("Rime", 4, 42)]
    [InlineData("Ardeos", 4, 42)]
    [InlineData("Elarion", 4, 42)]
    [InlineData("Gunde", 4, 42)]
    [InlineData("Mara", 4, 42)]
    [InlineData("Tariq", 4, 42)]
    public void Patient_Soul_Gives_Expertise_Rating_While_You_Stand_Still(string hero, int rank, double rating)
    {
        var fight = StepFights.Of(hero, augmentations: [new(PatientSoul.SigilId, rank)]);

        using var check = new Checks(fight);
        check.True(fight.Has(PatientSoul.Buff));
        check.Equal(rating * 0.0016, fight.Expertise());
    }

    [Fact]
    public void Patient_Soul_Gives_5_Percent_Health()
    {
        var plainScenario = StepFights.Of("Rime");
        var patientScenario = StepFights.Of("Rime", augmentations: [new(PatientSoul.SigilId, 1)]);

        plainScenario.Wait(60);
        patientScenario.Wait(60);

        AssertRatio(1.05, patientScenario.Health() / plainScenario.Health());
    }
}
