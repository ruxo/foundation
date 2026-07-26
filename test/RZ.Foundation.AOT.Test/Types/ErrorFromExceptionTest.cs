using JetBrains.Annotations;

namespace RZ.Foundation.Types;

/// <summary>
/// Covers the exception-to-error-code mapping, in particular the cancellation and timeout cases that
/// used to be reported as <see cref="StandardErrorCodes.UNHANDLED"/>.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.Members)]
public sealed class ErrorFromExceptionTest
{
    [Test, DisplayName("OperationCanceledException maps to CANCELLED")]
    public async ValueTask Operation_cancelled_maps_to_cancelled() {
        var error = ErrorFrom.Exception(new OperationCanceledException("stopped"));

        await Assert.That(error.Is(StandardErrorCodes.CANCELLED)).IsTrue();
        await Assert.That(error.Message).IsEqualTo("stopped");
    }

    [Test, DisplayName("Bare TaskCanceledException maps to CANCELLED")]
    public async ValueTask Task_cancelled_maps_to_cancelled() {
        var error = ErrorFrom.Exception(new TaskCanceledException("stopped"));

        await Assert.That(error.Is(StandardErrorCodes.CANCELLED)).IsTrue();
    }

    [Test, DisplayName("TaskCanceledException wrapping TimeoutException maps to TIMEOUT")]
    public async ValueTask Task_cancelled_by_timeout_maps_to_timeout() {
        // This is the shape HttpClient produces when its own request timeout elapses (.NET 5+).
        var error = ErrorFrom.Exception(new TaskCanceledException("timed out", new TimeoutException("elapsed")));

        await Assert.That(error.Is(StandardErrorCodes.TIMEOUT)).IsTrue().Because("the timeout case must be matched before the cancellation case");
    }

    [Test, DisplayName("TimeoutException maps to TIMEOUT")]
    public async ValueTask Timeout_maps_to_timeout() {
        var error = ErrorFrom.Exception(new TimeoutException("elapsed"));

        await Assert.That(error.Is(StandardErrorCodes.TIMEOUT)).IsTrue();
    }

    [Test, DisplayName("An undecorated exception still maps to UNHANDLED")]
    public async ValueTask Plain_exception_maps_to_unhandled() {
        var error = ErrorFrom.Exception(new InvalidOperationException("boom"));

        await Assert.That(error.Is(StandardErrorCodes.UNHANDLED)).IsTrue();
        await Assert.That(error.Message).IsEqualTo("boom");
    }

    [Test, DisplayName("A decorated exception still maps to its declared code")]
    public async ValueTask Decorated_exception_maps_to_declared_code() {
        var error = ErrorFrom.Exception(new DecoratedException());

        await Assert.That(error.Is("decorated-code")).IsTrue();
    }

    [Test, DisplayName("The inner exception is still mapped when the outer one is a cancellation")]
    public async ValueTask Cancellation_preserves_inner_error() {
        var error = ErrorFrom.Exception(new TaskCanceledException("timed out", new TimeoutException("elapsed")));

        await Assert.That(error.InnerError).IsNotNull();
        await Assert.That(error.InnerError!.Is(StandardErrorCodes.TIMEOUT)).IsTrue();
    }

    [Test, DisplayName("An AggregateException reports every inner exception as a sub-error")]
    public async ValueTask Aggregate_exception_reports_all_inner_errors() {
        var aggregate = new AggregateException(new InvalidOperationException("first"),
                                               new TimeoutException("second"),
                                               new OperationCanceledException("third"));

        var error = ErrorFrom.Exception(aggregate);

        await Assert.That(error.SubErrors).IsNotNull();

        var subErrors = error.SubErrors!.ToArray();
        await Assert.That(subErrors.Length).IsEqualTo(3).Because("no sibling failure may be dropped");
        await Assert.That(subErrors[0].Message).IsEqualTo("first");
        // Each sub-error is mapped through the same code rules.
        await Assert.That(subErrors[1].Is(StandardErrorCodes.TIMEOUT)).IsTrue();
        await Assert.That(subErrors[2].Is(StandardErrorCodes.CANCELLED)).IsTrue();

        // Characterises current behaviour: AggregateException.InnerException is InnerExceptions[0],
        // so the first failure is reported both as InnerError and as SubErrors[0].
        await Assert.That(error.InnerError!.Message).IsEqualTo("first");
    }

    [Test, DisplayName("A non-aggregate exception has no sub-errors")]
    public async ValueTask Plain_exception_has_no_sub_errors() {
        var error = ErrorFrom.Exception(new InvalidOperationException("boom", new TimeoutException("inner")));

        await Assert.That(error.SubErrors).IsNull();
        await Assert.That(error.InnerError!.Is(StandardErrorCodes.TIMEOUT)).IsTrue();
    }

    [ErrorInfo("decorated-code")]
    sealed class DecoratedException() : Exception("decorated");
}
