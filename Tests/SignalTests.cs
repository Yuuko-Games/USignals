using System;
using NUnit.Framework;
using USignals;

[TestFixture]
public class SignalTests
{
    [Test]
    public void Signal_StoresInitialValue()
    {
        var signal = new Signal<int>(10);
        Assert.AreEqual(10, signal.Value);
    }

    [Test]
    public void Signal_UpdatesValue()
    {
        var signal = new Signal<int>(5);
        Assert.AreEqual(5, signal.Value);

        signal.Value = 20;
        Assert.AreEqual(20, signal.Value);
    }

    [Test]
    public void Signal_ThrowsOnComputedValueSet()
    {
        var dependency = new Signal<bool>(true);
        var signal = new Signal<int>(() => dependency.Value ? 42 : 0);
        Assert.Throws<InvalidOperationException>(() => signal.Value = 10);
    }

    [Test]
    public void Signal_TriggersOnUpdatedEvent()
    {
        var signal = new Signal<int>(1);
        bool eventTriggered = false;

        signal.OnUpdated += () => eventTriggered = true;
        signal.Value = 2;

        Assert.IsTrue(eventTriggered);
    }

    [Test]
    public void Signal_TriggersOnChangedOnlyOnChange()
    {
        var signal = new Signal<int>(1);
        bool eventTriggered = false;

        signal.OnChanged += () => eventTriggered = true;
        signal.Value = 1; // No change, event should not trigger
        Assert.IsFalse(eventTriggered);

        signal.Value = 2; // Value changes, event should trigger
        Assert.IsTrue(eventTriggered);
    }

    [Test]
    public void ComputedSignal_RecomputesOnDependencyChange()
    {
        var baseSignal = new Signal<int>(2);
        var computedSignal = new Signal<int>(() => baseSignal.Value * 2);

        Assert.AreEqual(4, computedSignal.Value);

        baseSignal.Value = 3;
        Assert.AreEqual(6, computedSignal.Value);
    }

    [Test]
    public void ComputedSignal_ThrowsOnNoImplicitDependencies()
    {
        Assert.Throws<InvalidOperationException>(() => new Signal<int>(() => 10));
    }

    [Test]
    public void ComputedSignal_ThrowsOnSelfCircularDependency()
    {
        var source = new Signal<int>(1);
        var signal = new Signal<int>(() => source.Value + 1);

        Assert.Throws<InvalidOperationException>(() => signal.UpdateCompute(() => signal.Value + 1));

        Assert.AreEqual(2, signal.Value);

        source.Value = 2;
        Assert.AreEqual(3, signal.Value);
    }

    [Test]
    public void ComputedSignal_ThrowsOnCircularDependencyUpdate()
    {
        var seed = new Signal<int>(0);
        var signalB = new Signal<int>(() => seed.Value + 1);
        var signalA = new Signal<int>(() => signalB.Value + 1);

        Assert.Throws<InvalidOperationException>(() => signalB.UpdateCompute(() => signalA.Value + 1));

        Assert.AreEqual(1, signalB.Value);
        Assert.AreEqual(2, signalA.Value);

        seed.Value = 2;
        Assert.AreEqual(3, signalB.Value);
        Assert.AreEqual(4, signalA.Value);
    }

    [Test]
    public void Signal_Refresh_TriggersOnUpdated()
    {
        var signal = new Signal<int>(5);
        bool eventTriggered = false;

        signal.OnUpdated += () => eventTriggered = true;
        signal.Refresh();

        Assert.IsTrue(eventTriggered);
    }

    [Test]
    public void Signal_Dispose_CleansUp()
    {
        var signal = new Signal<int>(1);
        var computedSignal = new Signal<int>(() => signal.Value + 1);

        computedSignal.Dispose();
        computedSignal.Dispose();

        Assert.DoesNotThrow(() => signal.Value = 2);
        Assert.AreEqual(2, signal.Value);
    }

    [Test]
    public void Signal_Dispose_RejectsFurtherUse()
    {
        var signal = new Signal<int>(1);

        signal.Dispose();

        Assert.Throws<ObjectDisposedException>(() => _ = signal.Value);
        Assert.Throws<ObjectDisposedException>(() => signal.Value = 2);
        Assert.Throws<ObjectDisposedException>(() => signal.Refresh());
    }

    [Test]
    public void ComputedSignal_Dispose_RejectsFurtherUse()
    {
        var dependency = new Signal<int>(1);
        var computedSignal = new Signal<int>(() => dependency.Value + 1);

        computedSignal.Dispose();

        Assert.Throws<ObjectDisposedException>(() => _ = computedSignal.Value);
        Assert.Throws<ObjectDisposedException>(() => computedSignal.UpdateCompute(() => dependency.Value + 2));
        Assert.Throws<ObjectDisposedException>(() => computedSignal.Refresh());
        Assert.DoesNotThrow(() => dependency.Value = 2);
    }

    [Test]
    public void ComputedSignal_OnChanged_TriggersCorrectly()
    {
        var signal = new Signal<int>(2);
        var computedSignal = new Signal<int>(() => signal.Value % 2);

        bool signalDistinctTriggered = false;
        bool computedDistinctTriggered = false;

        signal.OnChanged += () => signalDistinctTriggered = true;
        computedSignal.OnChanged += () => computedDistinctTriggered = true;

        signal.Value = 4; // Same computed value, should not trigger computedDistinct
        Assert.IsTrue(signalDistinctTriggered);
        Assert.IsFalse(computedDistinctTriggered);

        signalDistinctTriggered = false;
        computedDistinctTriggered = false;

        signal.Value = 3; // Different computed value, should trigger both
        Assert.IsTrue(signalDistinctTriggered);
        Assert.IsTrue(computedDistinctTriggered);
    }

    [Test]
    public void ComputedSignal_OnUpdated_TriggersWhenDependencyChanges()
    {
        var baseSignal = new Signal<int>(2);
        var computedSignal = new Signal<int>(() => baseSignal.Value * 2);

        bool computedUpdatedTriggered = false;
        computedSignal.OnUpdated += () => computedUpdatedTriggered = true;

        baseSignal.Value = 3; // Should trigger OnUpdated on computedSignal

        Assert.IsTrue(computedUpdatedTriggered);
    }


    [Test]
    public void ComputedSignal_ChainedUpdatesWorkCorrectly()
    {
        var signalA = new Signal<int>(5);
        var signalB = new Signal<int>(10);
        var signalC = new Signal<int>(() => signalA.Value + signalB.Value);
        var signalD = new Signal<int>(() => signalC.Value * 2);

        Assert.AreEqual(15, signalC.Value);
        Assert.AreEqual(30, signalD.Value);

        signalA.Value = 15; // Should update signalC and signalD

        Assert.AreEqual(15, signalA.Value);
        Assert.AreEqual(10, signalB.Value);
        Assert.AreEqual(25, signalC.Value);
        Assert.AreEqual(50, signalD.Value);
    }

    [Test]
    public void ComputedSignal_UpdateCompute_RecomputesAndUpdatesChildren()
    {
        var baseSignal = new Signal<int>(2);
        var computedSignal = new Signal<int>(() => baseSignal.Value * 2);
        var childSignal = new Signal<int>(() => computedSignal.Value + 1);

        Assert.AreEqual(4, computedSignal.Value);
        Assert.AreEqual(5, childSignal.Value);

        computedSignal.UpdateCompute(() => baseSignal.Value * 3);

        Assert.AreEqual(6, computedSignal.Value);
        Assert.AreEqual(7, childSignal.Value);
    }

    [Test]
    public void Signal_UpdateCompute_ThrowsOnValueSignal()
    {
        var signal = new Signal<int>(3);

        Assert.Throws<InvalidOperationException>(() => signal.UpdateCompute(() => 10));
    }

    [Test]
    public void ComputedSignal_TracksDependenciesAndRecomputes()
    {
        var a = new Signal<int>(1);
        var b = new Signal<int>(2);
        var c = new Signal<int>(3);
        var computed = new Signal<int>(() => a.Value + b.Value * c.Value);

        Assert.AreEqual(7, computed.Value);

        a.Value = 5;
        Assert.AreEqual(11, computed.Value);

        b.Value = 4;
        Assert.AreEqual(17, computed.Value);

        c.Value = 10;
        Assert.AreEqual(45, computed.Value);
    }

    [Test]
    public void ComputedSignal_SwitchesTrackedDependenciesAcrossRecompute()
    {
        var selector = new Signal<bool>(true);
        var left = new Signal<int>(1);
        var right = new Signal<int>(10);
        var computed = new Signal<int>(() => selector.Value ? left.Value : right.Value);

        Assert.AreEqual(1, computed.Value);

        right.Value = 11;
        Assert.AreEqual(1, computed.Value);

        selector.Value = false;
        Assert.AreEqual(11, computed.Value);

        left.Value = 2;
        Assert.AreEqual(11, computed.Value);

        right.Value = 12;
        Assert.AreEqual(12, computed.Value);
    }

    [Test]
    public void ComputedSignal_TracksDependenciesAcrossComplexGraph()
    {
        var a = new Signal<int>(1);
        var b = new Signal<int>(2);
        var c = new Signal<int>(3);
        var d = new Signal<int>(4);
        var e = new Signal<int>(5);

        var sum1 = new Signal<int>(() => a.Value + b.Value + c.Value);
        var sum2 = new Signal<int>(() => d.Value + e.Value);
        var mix = new Signal<int>(() => sum1.Value * sum2.Value);
        var alt = new Signal<int>(() => mix.Value - a.Value + d.Value);
        var root = new Signal<int>(() => alt.Value + mix.Value + sum2.Value);

        Assert.AreEqual(120, root.Value);

        a.Value = 2;
        Assert.AreEqual(137, root.Value);

        d.Value = 6;
        Assert.AreEqual(169, root.Value);

        e.Value = 7;
        Assert.AreEqual(199, root.Value);

        b.Value = 10;
        Assert.AreEqual(407, root.Value);
    }

    [Test]
    public void ComputedSignal_KeepsDependenciesWhenRecomputeReadsNoSignal()
    {
        bool isEnabled = true;
        var source = new Signal<int>(1);
        var computed = new Signal<int>(() => isEnabled ? source.Value : -1);

        isEnabled = false;
        Assert.DoesNotThrow(() => source.Value = 2);
        Assert.AreEqual(-1, computed.Value);

        isEnabled = true;
        source.Value = 3;
        Assert.AreEqual(3, computed.Value);
    }

    [Test]
    public void ComputedSignal_DoesNotTrackSignalsReadByEventHandlers()
    {
        var input = new Signal<int>(1);
        var sideEffect = new Signal<int>(0);
        var health = new Signal<int>(100);
        int computeCount = 0;

        sideEffect.OnChanged += () => _ = health.Value;

        var computed = new Signal<int>(() =>
        {
            computeCount++;
            var value = input.Value;
            sideEffect.Value = value;
            return value;
        });

        input.Value = 2;
        int countAfterInputChange = computeCount;

        health.Value = 50;
        Assert.AreEqual(countAfterInputChange, computeCount);
        Assert.AreEqual(2, computed.Value);
    }

    [Test]
    public void ComputedSignal_RecomputeRequestedDuringEvaluationUsesLatestValue()
    {
        var source = new Signal<int>(0);
        var echo = new Signal<int>(0);
        var computed = new Signal<int>(() =>
        {
            var value = source.Value;
            echo.Value = value;
            return value;
        });

        echo.OnChanged += () =>
        {
            if (echo.Value == 1) source.Value = 5;
        };

        source.Value = 1;

        Assert.AreEqual(5, computed.Value);
        Assert.AreEqual(5, echo.Value);
    }

    [Test]
    public void ComputedSignal_ThrowsWhenItKeepsInvalidatingItself()
    {
        var source = new Signal<int>(0);
        var echo = new Signal<int>(0);
        var computed = new Signal<int>(() =>
        {
            var value = source.Value;
            echo.Value = value;
            return value;
        });

        echo.OnUpdated += () => source.Value = source.Value + 1;

        Assert.Throws<InvalidOperationException>(() => source.Value = 1);
        GC.KeepAlive(computed);
    }

    [Test]
    public void Signal_ToString_ReturnsValueAsString()
    {
        var signal = new Signal<int>(5);
        var computed = new Signal<string>(() => $"#{signal.Value}");

        Assert.AreEqual("5", signal.ToString());
        Assert.AreEqual("#5", computed.ToString());
    }

    [Test]
    public void Signal_OnUpdated_FiresOnEverySetEvenIfUnchanged()
    {
        var signal = new Signal<int>(1);
        int updatedCount = 0;
        int changedCount = 0;

        signal.OnUpdated += () => updatedCount++;
        signal.OnChanged += () => changedCount++;

        signal.Value = 1;
        signal.Value = 1;
        signal.Value = 2;

        Assert.AreEqual(3, updatedCount);
        Assert.AreEqual(1, changedCount);
    }

    [Test]
    public void Signal_OnChanged_HandlesNullReferenceValues()
    {
        var signal = new Signal<string>((string)null);
        int changedCount = 0;
        signal.OnChanged += () => changedCount++;

        signal.Value = null;
        Assert.AreEqual(0, changedCount);

        signal.Value = "a";
        Assert.AreEqual(1, changedCount);

        signal.Value = null;
        Assert.AreEqual(2, changedCount);
        Assert.IsNull(signal.Value);
    }

    [Test]
    public void Signal_EventUnsubscribe_StopsNotifications()
    {
        var signal = new Signal<int>(0);
        int updatedCount = 0;
        void Handler() => updatedCount++;

        signal.OnUpdated += Handler;
        signal.Value = 1;
        signal.OnUpdated -= Handler;
        signal.Value = 2;

        Assert.AreEqual(1, updatedCount);
    }

    [Test]
    public void ComputedSignal_Constructor_ThrowsOnNullCompute()
    {
        Assert.Throws<ArgumentNullException>(() => new Signal<int>((Func<int>)null));
    }

    [Test]
    public void ComputedSignal_SupportsDependenciesOfDifferentTypes()
    {
        var isVisible = new Signal<bool>(true);
        var name = new Signal<string>("Player");
        var level = new Signal<int>(3);
        var label = new Signal<string>(() => isVisible.Value ? $"{name.Value} Lv{level.Value}" : string.Empty);

        Assert.AreEqual("Player Lv3", label.Value);

        level.Value = 4;
        Assert.AreEqual("Player Lv4", label.Value);

        isVisible.Value = false;
        Assert.AreEqual(string.Empty, label.Value);
    }

    [Test]
    public void ComputedSignal_DiamondDependencyResolvesToFinalValue()
    {
        var a = new Signal<int>(1);
        var b = new Signal<int>(() => a.Value + 1);
        var c = new Signal<int>(() => a.Value * 2);
        var d = new Signal<int>(() => b.Value + c.Value);

        Assert.AreEqual(4, d.Value);

        a.Value = 5;
        Assert.AreEqual(16, d.Value);
    }

    [Test]
    public void ComputedSignal_RecomputesWhenDependencyIsRefreshed()
    {
        int multiplier = 2;
        var source = new Signal<int>(3);
        var computed = new Signal<int>(() => source.Value * multiplier);

        Assert.AreEqual(6, computed.Value);

        multiplier = 3;
        source.Refresh();
        Assert.AreEqual(9, computed.Value);
    }

    [Test]
    public void ComputedSignal_Refresh_RecomputesChildren()
    {
        int offset = 0;
        var source = new Signal<int>(1);
        var computed = new Signal<int>(() => source.Value * 10);
        var child = new Signal<int>(() => computed.Value + offset);

        offset = 5;
        computed.Refresh();

        Assert.AreEqual(15, child.Value);
    }

    [Test]
    public void ComputedSignal_UpdateCompute_ThrowsOnNull()
    {
        var source = new Signal<int>(1);
        var computed = new Signal<int>(() => source.Value);

        Assert.Throws<ArgumentNullException>(() => computed.UpdateCompute(null));
    }

    [Test]
    public void ComputedSignal_UpdateCompute_SwitchesDependencies()
    {
        var oldSource = new Signal<int>(1);
        var newSource = new Signal<int>(10);
        var computed = new Signal<int>(() => oldSource.Value);
        int updatedCount = 0;
        computed.OnUpdated += () => updatedCount++;

        computed.UpdateCompute(() => newSource.Value);
        Assert.AreEqual(10, computed.Value);
        updatedCount = 0;

        oldSource.Value = 2;
        Assert.AreEqual(0, updatedCount);

        newSource.Value = 11;
        Assert.AreEqual(1, updatedCount);
        Assert.AreEqual(11, computed.Value);
    }

    [Test]
    public void ComputedSignal_UpdateCompute_WithoutDependencies_KeepsPreviousCompute()
    {
        var source = new Signal<int>(1);
        var computed = new Signal<int>(() => source.Value + 1);

        Assert.Throws<InvalidOperationException>(() => computed.UpdateCompute(() => 42));
        Assert.AreEqual(2, computed.Value);

        source.Value = 5;
        Assert.AreEqual(6, computed.Value);
    }

    [Test]
    public void ComputedSignal_Dispose_StopsRecomputing()
    {
        var source = new Signal<int>(1);
        int computeCount = 0;
        var computed = new Signal<int>(() =>
        {
            computeCount++;
            return source.Value;
        });

        computed.Dispose();
        source.Value = 2;

        Assert.AreEqual(1, computeCount);
    }

    [Test]
    public void ComputedSignal_CreatedInsideAnotherCompute_TracksItsOwnDependencies()
    {
        var outerSource = new Signal<int>(1);
        var innerSource = new Signal<int>(10);
        Signal<int> inner = null;
        int outerComputeCount = 0;

        var outer = new Signal<int>(() =>
        {
            outerComputeCount++;
            inner ??= new Signal<int>(() => innerSource.Value * 2);
            return outerSource.Value;
        });

        Assert.AreEqual(1, outerComputeCount);
        Assert.AreEqual(20, inner.Value);

        innerSource.Value = 11;
        Assert.AreEqual(22, inner.Value);
        Assert.AreEqual(1, outerComputeCount);

        outerSource.Value = 2;
        Assert.AreEqual(2, outer.Value);
        Assert.AreEqual(2, outerComputeCount);
    }
}
