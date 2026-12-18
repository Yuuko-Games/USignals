using System;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using USignals;

[TestFixture]
public class UtilsTests
{
    [Test]
    public void SignalAsset_TriggersEventsCorrectly()
    {
        var asset = ScriptableObject.CreateInstance<IntSignalAsset>();

        int changedCount = 0;
        int updatedCount = 0;

        asset.OnChanged += () => changedCount++;
        asset.OnUpdated += () => updatedCount++;

        asset.Value = 1;
        asset.Value = 1;
        asset.Value = 2;

        Assert.AreEqual(2, changedCount);
        Assert.AreEqual(3, updatedCount);

        UnityEngine.Object.DestroyImmediate(asset);
    }

    [Test]
    public void TMPTextSignalBinder_UpdatesTextFromSignal()
    {
        var asset = ScriptableObject.CreateInstance<IntSignalAsset>();
        asset.Value = 7;

        var gameObject = new GameObject("TMPTextSignalBinder_Test");
        var text = gameObject.AddComponent<TextMeshProUGUI>();
        var binder = gameObject.AddComponent<TMPTextSignalBinder>();

        SetPrivateField(binder, "_format", "Value: {0}");
        SetPrivateField(binder, "_useChangedEvent", true);
        InvokePrivateMethod(binder, "Awake");
        binder.SetSource(asset);
        InvokePrivateMethod(binder, "OnEnable");

        Assert.AreEqual("Value: 7", text.text);

        asset.Value = 9;
        Assert.AreEqual("Value: 9", text.text);

        UnityEngine.Object.DestroyImmediate(gameObject);
        UnityEngine.Object.DestroyImmediate(asset);
    }

    [Test]
    public void ActiveFromBoolSignal_TogglesGameObject()
    {
        var asset = ScriptableObject.CreateInstance<BoolSignalAsset>();
        asset.Value = false;

        var gameObject = new GameObject("ActiveFromBoolSignal_Test");
        var binder = gameObject.AddComponent<ActiveFromBoolSignal>();

        SetPrivateField(binder, "_invert", false);
        SetPrivateField(binder, "_useChangedEvent", true);
        binder.SetSource(asset);
        InvokePrivateMethod(binder, "Awake");

        Assert.IsFalse(gameObject.activeSelf);

        asset.Value = true;
        Assert.IsTrue(gameObject.activeSelf);

        UnityEngine.Object.DestroyImmediate(gameObject);
        UnityEngine.Object.DestroyImmediate(asset);
    }

    [Test]
    public void ActiveFromBoolSignal_InvertsValueWhenConfigured()
    {
        var asset = ScriptableObject.CreateInstance<BoolSignalAsset>();
        asset.Value = true;

        var gameObject = new GameObject("ActiveFromBoolSignal_Invert_Test");
        var binder = gameObject.AddComponent<ActiveFromBoolSignal>();

        SetPrivateField(binder, "_invert", true);
        SetPrivateField(binder, "_useChangedEvent", true);
        binder.SetSource(asset);
        InvokePrivateMethod(binder, "Awake");

        Assert.IsFalse(gameObject.activeSelf);

        asset.Value = false;
        Assert.IsTrue(gameObject.activeSelf);

        UnityEngine.Object.DestroyImmediate(gameObject);
        UnityEngine.Object.DestroyImmediate(asset);
    }

    [Test]
    public void SerializedFields_AreNotReadonly()
    {
        // Unity does not serialize readonly fields, so Inspector values would be ignored.
        AssertNotReadonly(typeof(SignalAsset<int>), "_initialValue");
        AssertNotReadonly(typeof(ActiveFromBoolSignal), "_invert");
        AssertNotReadonly(typeof(ActiveFromBoolSignal), "_useChangedEvent");
        AssertNotReadonly(typeof(ActiveFromBoolSignal), "_target");
        AssertNotReadonly(typeof(TMPTextSignalBinder), "_format");
        AssertNotReadonly(typeof(TMPTextSignalBinder), "_useChangedEvent");
    }

    [Test]
    public void ActiveFromBoolSignal_TogglesTargetGameObject()
    {
        var asset = ScriptableObject.CreateInstance<BoolSignalAsset>();
        asset.Value = false;

        var host = new GameObject("ActiveFromBoolSignal_Host");
        var target = new GameObject("ActiveFromBoolSignal_Target");
        var binder = host.AddComponent<ActiveFromBoolSignal>();

        SetPrivateField(binder, "_target", target);
        binder.SetSource(asset);
        InvokePrivateMethod(binder, "Awake");

        Assert.IsTrue(host.activeSelf);
        Assert.IsFalse(target.activeSelf);

        asset.Value = true;
        Assert.IsTrue(target.activeSelf);

        UnityEngine.Object.DestroyImmediate(host);
        UnityEngine.Object.DestroyImmediate(target);
        UnityEngine.Object.DestroyImmediate(asset);
    }

    [Test]
    public void ActiveFromBoolSignal_KeepsListeningWhileItsGameObjectIsInactive()
    {
        var asset = ScriptableObject.CreateInstance<BoolSignalAsset>();
        asset.Value = true;

        var gameObject = new GameObject("ActiveFromBoolSignal_SelfToggle_Test");
        var binder = gameObject.AddComponent<ActiveFromBoolSignal>();

        binder.SetSource(asset);
        InvokePrivateMethod(binder, "Awake");

        // The component has no OnDisable unbinding, so deactivating its own GameObject keeps the subscription.
        Assert.IsNull(typeof(ActiveFromBoolSignal).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic));

        asset.Value = false;
        Assert.IsFalse(gameObject.activeSelf);

        asset.Value = true;
        Assert.IsTrue(gameObject.activeSelf);

        UnityEngine.Object.DestroyImmediate(gameObject);
        UnityEngine.Object.DestroyImmediate(asset);
    }

    [Test]
    public void TMPTextSignalBinder_SetSourceWhileDisabled_BindsOnlyOnce()
    {
        var asset = ScriptableObject.CreateInstance<IntSignalAsset>();
        asset.Value = 7;

        var gameObject = new GameObject("TMPTextSignalBinder_Disabled_Test");
        var text = gameObject.AddComponent<TextMeshProUGUI>();
        var binder = gameObject.AddComponent<TMPTextSignalBinder>();

        SetPrivateField(binder, "_format", "Value: {0}");
        InvokePrivateMethod(binder, "Awake");
        binder.SetSource(asset);
        InvokePrivateMethod(binder, "OnEnable");
        Assert.AreEqual("Value: 7", text.text);

        InvokePrivateMethod(binder, "OnDisable");
        asset.Value = 9;
        Assert.AreEqual("Value: 7", text.text);

        UnityEngine.Object.DestroyImmediate(gameObject);
        UnityEngine.Object.DestroyImmediate(asset);
    }

    [Test]
    public void SignalAsset_KeepsSignalInstanceWhenReEnabled()
    {
        var asset = ScriptableObject.CreateInstance<IntSignalAsset>();
        var other = new Signal<int>(0);
        asset.Value = 5;

        var signalBefore = asset.Signal;
        var computed = new Signal<int>(() => asset.Value + other.Value);
        Assert.AreEqual(5, computed.Value);

        InvokePrivateMethod(asset, "OnEnable");

        Assert.AreSame(signalBefore, asset.Signal);
        Assert.AreEqual(0, asset.Value);
        Assert.AreEqual(0, computed.Value);

        Assert.DoesNotThrow(() => other.Value = 1);
        Assert.AreEqual(1, computed.Value);

        asset.Value = 3;
        Assert.AreEqual(4, computed.Value);

        UnityEngine.Object.DestroyImmediate(asset);
    }

    [Test]
    public void SignalAsset_DisposesSignalWhenDestroyed()
    {
        var asset = ScriptableObject.CreateInstance<IntSignalAsset>();
        var signal = asset.Signal;

        UnityEngine.Object.DestroyImmediate(asset);

        Assert.Throws<ObjectDisposedException>(() => _ = signal.Value);
    }

    private static void AssertNotReadonly(Type type, string fieldName)
    {
        var field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"Field '{fieldName}' not found on {type.Name}.");
        Assert.IsFalse(field.IsInitOnly, $"{type.Name}.{fieldName} is readonly, so Unity will not serialize it.");
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null)
        {
            throw new InvalidOperationException($"Field '{fieldName}' not found on {target.GetType().Name}.");
        }

        field.SetValue(target, value);
    }

    private static void InvokePrivateMethod(object target, string methodName)
    {
        var method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        if (method == null)
        {
            throw new InvalidOperationException($"Method '{methodName}' not found on {target.GetType().Name}.");
        }

        method.Invoke(target, null);
    }
}
