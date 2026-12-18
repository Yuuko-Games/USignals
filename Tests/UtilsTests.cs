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

    [Test]
    public void SignalAsset_UsesSerializedInitialValue()
    {
        var asset = ScriptableObject.CreateInstance<IntSignalAsset>();
        SetPrivateField(asset, "_initialValue", 42);

        InvokePrivateMethod(asset, "OnEnable");

        Assert.AreEqual(42, asset.Value);

        UnityEngine.Object.DestroyImmediate(asset);
    }

    [Test]
    public void SignalAsset_ValueAsString_FormatsValue()
    {
        var intAsset = ScriptableObject.CreateInstance<IntSignalAsset>();
        var stringAsset = ScriptableObject.CreateInstance<StringSignalAsset>();

        intAsset.Value = 5;
        Assert.AreEqual("5", intAsset.ValueAsString);

        stringAsset.Value = null;
        Assert.AreEqual(string.Empty, stringAsset.ValueAsString);

        stringAsset.Value = "hello";
        Assert.AreEqual("hello", stringAsset.ValueAsString);

        UnityEngine.Object.DestroyImmediate(intAsset);
        UnityEngine.Object.DestroyImmediate(stringAsset);
    }

    [Test]
    public void SignalAsset_SignalPropertySharesStateWithValue()
    {
        var asset = ScriptableObject.CreateInstance<FloatSignalAsset>();
        var doubled = new Signal<float>(() => asset.Signal.Value * 2f);

        asset.Value = 1.5f;
        Assert.AreEqual(1.5f, asset.Signal.Value);
        Assert.AreEqual(3f, doubled.Value);

        asset.Signal.Value = 2f;
        Assert.AreEqual(2f, asset.Value);
        Assert.AreEqual(4f, doubled.Value);

        UnityEngine.Object.DestroyImmediate(asset);
    }

    [Test]
    public void SignalAsset_EventUnsubscribe_StopsNotifications()
    {
        var asset = ScriptableObject.CreateInstance<IntSignalAsset>();
        int updatedCount = 0;
        int changedCount = 0;
        void OnUpdated() => updatedCount++;
        void OnChanged() => changedCount++;

        asset.OnUpdated += OnUpdated;
        asset.OnChanged += OnChanged;
        asset.Value = 1;

        asset.OnUpdated -= OnUpdated;
        asset.OnChanged -= OnChanged;
        asset.Value = 2;

        Assert.AreEqual(1, updatedCount);
        Assert.AreEqual(1, changedCount);

        UnityEngine.Object.DestroyImmediate(asset);
    }

    [Test]
    public void TMPTextSignalBinder_UpdatedEventMode_RefreshesOnUnchangedValue()
    {
        var asset = ScriptableObject.CreateInstance<IntSignalAsset>();
        asset.Value = 3;

        var gameObject = new GameObject("TMPTextSignalBinder_Updated_Test");
        var text = gameObject.AddComponent<TextMeshProUGUI>();
        var binder = gameObject.AddComponent<TMPTextSignalBinder>();

        SetPrivateField(binder, "_useChangedEvent", false);
        InvokePrivateMethod(binder, "Awake");
        binder.SetSource(asset);
        InvokePrivateMethod(binder, "OnEnable");
        Assert.AreEqual("3", text.text);

        text.text = "overwritten";
        asset.Value = 3;
        Assert.AreEqual("3", text.text);

        UnityEngine.Object.DestroyImmediate(gameObject);
        UnityEngine.Object.DestroyImmediate(asset);
    }

    [Test]
    public void TMPTextSignalBinder_ChangedEventMode_IgnoresUnchangedValue()
    {
        var asset = ScriptableObject.CreateInstance<IntSignalAsset>();
        asset.Value = 3;

        var gameObject = new GameObject("TMPTextSignalBinder_Changed_Test");
        var text = gameObject.AddComponent<TextMeshProUGUI>();
        var binder = gameObject.AddComponent<TMPTextSignalBinder>();

        InvokePrivateMethod(binder, "Awake");
        binder.SetSource(asset);
        InvokePrivateMethod(binder, "OnEnable");

        text.text = "overwritten";
        asset.Value = 3;
        Assert.AreEqual("overwritten", text.text);

        asset.Value = 4;
        Assert.AreEqual("4", text.text);

        UnityEngine.Object.DestroyImmediate(gameObject);
        UnityEngine.Object.DestroyImmediate(asset);
    }

    [Test]
    public void TMPTextSignalBinder_SetSource_SwapsAndClearsSource()
    {
        var first = ScriptableObject.CreateInstance<IntSignalAsset>();
        var second = ScriptableObject.CreateInstance<StringSignalAsset>();
        first.Value = 1;
        second.Value = "two";

        var gameObject = new GameObject("TMPTextSignalBinder_Swap_Test");
        var text = gameObject.AddComponent<TextMeshProUGUI>();
        var binder = gameObject.AddComponent<TMPTextSignalBinder>();

        InvokePrivateMethod(binder, "Awake");
        InvokePrivateMethod(binder, "OnEnable");
        binder.SetSource(first);
        Assert.AreEqual("1", text.text);

        binder.SetSource(second);
        Assert.AreEqual("two", text.text);

        first.Value = 10;
        Assert.AreEqual("two", text.text);

        Assert.DoesNotThrow(() => binder.SetSource(null));
        second.Value = "three";
        Assert.AreEqual("two", text.text);

        UnityEngine.Object.DestroyImmediate(gameObject);
        UnityEngine.Object.DestroyImmediate(first);
        UnityEngine.Object.DestroyImmediate(second);
    }

    [Test]
    public void ActiveFromBoolSignal_UpdatedEventMode_ReappliesOnUnchangedValue()
    {
        var asset = ScriptableObject.CreateInstance<BoolSignalAsset>();
        asset.Value = true;

        var host = new GameObject("ActiveFromBoolSignal_Updated_Host");
        var target = new GameObject("ActiveFromBoolSignal_Updated_Target");
        var binder = host.AddComponent<ActiveFromBoolSignal>();

        SetPrivateField(binder, "_target", target);
        SetPrivateField(binder, "_useChangedEvent", false);
        binder.SetSource(asset);
        InvokePrivateMethod(binder, "Awake");

        target.SetActive(false);
        asset.Value = true;
        Assert.IsTrue(target.activeSelf);

        UnityEngine.Object.DestroyImmediate(host);
        UnityEngine.Object.DestroyImmediate(target);
        UnityEngine.Object.DestroyImmediate(asset);
    }

    [Test]
    public void ActiveFromBoolSignal_SetSourceAfterAwake_SwapsSource()
    {
        var first = ScriptableObject.CreateInstance<BoolSignalAsset>();
        var second = ScriptableObject.CreateInstance<BoolSignalAsset>();
        first.Value = true;
        second.Value = false;

        var host = new GameObject("ActiveFromBoolSignal_Swap_Host");
        var target = new GameObject("ActiveFromBoolSignal_Swap_Target");
        var binder = host.AddComponent<ActiveFromBoolSignal>();

        SetPrivateField(binder, "_target", target);
        InvokePrivateMethod(binder, "Awake");
        binder.SetSource(first);
        Assert.IsTrue(target.activeSelf);

        binder.SetSource(second);
        Assert.IsFalse(target.activeSelf);

        first.Value = false;
        first.Value = true;
        Assert.IsFalse(target.activeSelf);

        second.Value = true;
        Assert.IsTrue(target.activeSelf);

        UnityEngine.Object.DestroyImmediate(host);
        UnityEngine.Object.DestroyImmediate(target);
        UnityEngine.Object.DestroyImmediate(first);
        UnityEngine.Object.DestroyImmediate(second);
    }

    [Test]
    public void ActiveFromBoolSignal_OnDestroy_StopsListening()
    {
        var asset = ScriptableObject.CreateInstance<BoolSignalAsset>();
        asset.Value = true;

        var host = new GameObject("ActiveFromBoolSignal_Destroy_Host");
        var target = new GameObject("ActiveFromBoolSignal_Destroy_Target");
        var binder = host.AddComponent<ActiveFromBoolSignal>();

        SetPrivateField(binder, "_target", target);
        binder.SetSource(asset);
        InvokePrivateMethod(binder, "Awake");
        InvokePrivateMethod(binder, "OnDestroy");

        asset.Value = false;
        Assert.IsTrue(target.activeSelf);

        UnityEngine.Object.DestroyImmediate(host);
        UnityEngine.Object.DestroyImmediate(target);
        UnityEngine.Object.DestroyImmediate(asset);
    }

    private static void AssertNotReadonly(Type type, string fieldName)
    {
        var field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"Field '{fieldName}' not found on {type.Name}.");
        Assert.IsFalse(field.IsInitOnly, $"{type.Name}.{fieldName} is readonly, so Unity will not serialize it.");
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        FieldInfo field = null;
        for (var type = target.GetType(); type != null && field == null; type = type.BaseType)
        {
            field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        }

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
