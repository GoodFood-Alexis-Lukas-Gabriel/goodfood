using System.ComponentModel.DataAnnotations;
using System.Reflection;
using SagaOrchestrator.Domain;

namespace SagaOrchestrator.Tests;

public class SagaCodesTests
{
    [Fact]
    public void Each_state_has_a_code_that_reads_back_to_it()
    {
        Assert.All(Enum.GetValues<SagaState>(), state => Assert.Equal(state, SagaStateCodes.Parse(SagaStateCodes.ToCode(state))));
    }

    [Fact]
    public void An_unknown_state_code_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SagaStateCodes.Parse("PAID"));
    }

    [Fact]
    public void Every_failure_reason_fits_in_its_column_and_in_cancel_order()
    {
        var reasons = typeof(SagaFailures).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.FieldType == typeof(string))
            .Select(field => (string)field.GetValue(null)!);

        // 200 : longueur maximale de reason dans apis/events/cancel-order.v1.schema.json.
        Assert.All(reasons, reason => Assert.InRange(reason.Length, 1, Math.Min(SagaFailures.MaxLength, 200)));
    }

    [Fact]
    public void The_default_timeouts_are_the_ones_decided_for_the_poc()
    {
        var timeouts = new SagaTimeouts();

        Assert.Equal((TimeSpan.FromSeconds(30), 3, TimeSpan.FromHours(2)), (timeouts.StepTimeout, timeouts.MaxAttempts, timeouts.DeliveryTimeout));
    }

    [Theory]
    [InlineData(0, 30)]
    [InlineData(3, 0)]
    public void Timeouts_without_attempts_or_without_delay_are_refused(int maxAttempts, int stepSeconds)
    {
        var timeouts = new SagaTimeouts { MaxAttempts = maxAttempts, StepTimeout = TimeSpan.FromSeconds(stepSeconds) };

        var valid = Validator.TryValidateObject(timeouts, new ValidationContext(timeouts), [], validateAllProperties: true);

        Assert.False(valid);
    }
}
