using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Training.Start;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>Spec 0022, AC-1: with the switch off the requests are those that the form sent before this feature.</summary>
[TestClass]
public sealed class TrainingRequestTests
{
    private static readonly string[] Recorded =
        File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", "training-requests-0023.txt"));

    [TestMethod]
    public async Task SwitchThatWasNeverOnChangesNoRequest() =>
        Assert.AreSequenceEqual(Recorded, await TrainingRequests.SendAllAsync(_ => { }));

    /// <summary>Every row that is possible is in the table, with numbers that are all outside their limits.</summary>
    [TestMethod]
    public async Task FilledTableThatIsSwitchedOffChangesNoRequest()
    {
        var rows = 0;

        var sent = await TrainingRequests.SendAllAsync(form =>
        {
            var (hasOwnName, name) = (!form.HasNameOfHost, form.Name);
            form.SetHasVariants(true);
            form.SetVariantCount(3);
            foreach (var setting in form.AvailableSettings.ToList())
            {
                form.AddVarying(setting);
                var row = form.Variants.Find(setting)!;
                if (!row.Field.IsBrain)
                {
                    form.SetNumber(row, 0, null);
                    form.SetNumber(row, 1, -12_345);
                    form.SetNumber(row, 2, 12_345);
                }
            }

            rows += form.Variants.Rows.Count;
            form.SetHasVariants(false);
            if (hasOwnName)
            {
                form.Name = name;
            }
        });

        Assert.AreSequenceEqual(Recorded, sent);
        Assert.IsGreaterThan(100, rows);
    }
}
