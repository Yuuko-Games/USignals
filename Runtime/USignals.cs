using System;
using System.Collections.Generic;

namespace USignals
{
    internal interface IComputedSignal
    {
        void RegisterDependency(ISignal dependency);
    }

    internal interface IDependencyGraphNode
    {
        bool DependsOn(ISignal target, HashSet<ISignal> visited);
    }

    internal static class SignalDependencyTracker
    {
        [ThreadStatic] private static Stack<IComputedSignal> _stack;

        public static void Begin(IComputedSignal signal)
        {
            _stack ??= new Stack<IComputedSignal>();

            _stack.Push(signal);
        }

        /// <summary>
        /// Stops tracking until the matching End(), so signals read by event handlers
        /// are not registered as dependencies of a computed signal that is being evaluated.
        /// </summary>
        public static void BeginUntracked()
        {
            _stack ??= new Stack<IComputedSignal>();

            _stack.Push(null);
        }

        public static void End()
        {
            _stack.Pop();
        }

        public static void TrackDependency(ISignal dependency)
        {
            if (_stack == null || _stack.Count == 0)
            {
                return;
            }

            _stack.Peek()?.RegisterDependency(dependency);
        }
    }

    public interface ISignal
    {
        event Action OnUpdated;
    }

    public class Signal<T> : IDisposable, ISignal, IComputedSignal, IDependencyGraphNode
    {
        private const string CircularDependencyMessage = "Circular dependency detected";
        private const int MaxEvaluationPasses = 100;

        private T _value;
        private bool _isEvaluating = false;
        private bool _isDisposed = false;
        private bool _recomputeRequested = false;
        private Func<T> _computeFunc;
        private readonly HashSet<ISignal> _dependencies = new();
        private HashSet<ISignal> _pendingDependencies;

        /// <summary>
        /// Event that is triggered when the value of the signal updates (even if unchanged).
        /// </summary>
        public event Action OnUpdated;

        /// <summary>
        /// Event that is triggered when the value of the signal changes.
        /// </summary>
        public event Action OnChanged;

        /// <summary>
        /// Value of the signal.
        /// </summary>
        public T Value
        {
            get
            {
                ThrowIfDisposed();
                SignalDependencyTracker.TrackDependency(this);
                return _value;
            }
            set
            {
                ThrowIfDisposed();

                if (_computeFunc != null)
                {
                    throw new InvalidOperationException("Cannot set value on a computed signal");
                }

                if (!_isEvaluating)
                {
                    bool isDifferent = !EqualityComparer<T>.Default.Equals(_value, value);

                    _value = value;

                    NotifyListeners(isDifferent);
                }
            }
        }

        /// <summary>
        /// Constructor for constant value signals
        /// </summary>
        /// <param name="initialValue">The initial value of the signal.</param>
        public Signal(T initialValue)
        {
            _value = initialValue;
        }

        /// <summary>
        /// Constructor for computed signals.
        /// </summary>
        /// <param name="computeFunc">
        ///     The function that computes the value of the signal.<br /><br />
        ///     Every signal whose Value it reads becomes a dependency, and the signal is recomputed when any of them updates.
        ///     It must read AT LEAST ONE signal on this first run.<br />
        ///     If a later run reads none, the previous dependencies are kept.
        /// </param>
        /// <exception cref="ArgumentNullException">If computeFunc is null</exception>
        /// <exception cref="InvalidOperationException">If computeFunc reads no signal, or creates a circular dependency</exception>
        public Signal(Func<T> computeFunc)
        {
            if (computeFunc == null)
            {
                throw new ArgumentNullException(nameof(computeFunc));
            }

            Run(computeFunc, requireDependencies: true);
        }

        /// <returns>The value as a string</returns>
        public override string ToString() => $"{Value}";

        /// <summary>
        /// Recomputes the value based on dependencies
        /// </summary>
        private void Recompute()
        {
            if (_isDisposed || _computeFunc == null)
            {
                return;
            }

            if (_isEvaluating)
            {
                // A dependency updated while this signal was evaluating (for example, the compute function wrote
                // to another signal). Rerun once the current evaluation is applied instead of nesting it.
                _recomputeRequested = true;
                return;
            }

            Run(_computeFunc, requireDependencies: false);
        }

        /// <summary>
        /// Triggers the OnUpdated event. It will notify all the child signals that depend on this signal.
        /// </summary>
        public void Refresh()
        {
            ThrowIfDisposed();
            NotifyListeners(isDifferent: false);
        }

        /// <summary>
        /// Updates the compute function for computed signals and recomputes the value.
        /// </summary>
        /// <param name="computeFunc">The new function that computes the value of the signal.</param>
        public void UpdateCompute(Func<T> computeFunc)
        {
            ThrowIfDisposed();

            if (_computeFunc == null)
            {
                throw new InvalidOperationException("Cannot update compute function on a non-computed signal");
            }

            if (computeFunc == null)
            {
                throw new ArgumentNullException(nameof(computeFunc));
            }

            if (_isEvaluating)
            {
                throw new InvalidOperationException("Cannot update the compute function while the signal is evaluating");
            }

            Run(computeFunc, requireDependencies: true);
        }

        /// <summary>
        /// Dispose the signal and clean dependencies.
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            ClearDependencies();
            OnUpdated = null;
            OnChanged = null;
            _pendingDependencies = null;
            _computeFunc = null;
            _recomputeRequested = false;
            _value = default;
            _isDisposed = true;
        }

        void IComputedSignal.RegisterDependency(ISignal dependency)
        {
            if (dependency == null)
            {
                return;
            }

            if (ReferenceEquals(dependency, this))
            {
                throw new InvalidOperationException(CircularDependencyMessage);
            }

            if (dependency is IDependencyGraphNode dependencyNode &&
                dependencyNode.DependsOn(this, new HashSet<ISignal>()))
            {
                throw new InvalidOperationException(CircularDependencyMessage);
            }

            _pendingDependencies?.Add(dependency);
        }

        bool IDependencyGraphNode.DependsOn(ISignal target, HashSet<ISignal> visited)
        {
            if (target == null || !visited.Add(this))
            {
                return false;
            }

            foreach (var dependency in _dependencies)
            {
                if (ReferenceEquals(dependency, target))
                {
                    return true;
                }

                if (dependency is IDependencyGraphNode dependencyNode &&
                    dependencyNode.DependsOn(target, visited))
                {
                    return true;
                }
            }

            return false;
        }

        private void ReplaceDependencies(HashSet<ISignal> nextDependencies)
        {
            foreach (var dependency in _dependencies)
            {
                if (!nextDependencies.Contains(dependency))
                {
                    dependency.OnUpdated -= Recompute;
                }
            }

            foreach (var dependency in nextDependencies)
            {
                if (_dependencies.Add(dependency))
                {
                    dependency.OnUpdated += Recompute;
                }
            }

            _dependencies.RemoveWhere(dependency => !nextDependencies.Contains(dependency));
        }

        /// <summary>
        /// Evaluates computeFunc, installs it as the compute function and applies the result.
        /// Recomputes requested by dependencies that updated during the evaluation run afterwards.
        /// </summary>
        private void Run(Func<T> computeFunc, bool requireDependencies)
        {
            var evaluation = Evaluate(computeFunc, requireDependencies);

            if (_isDisposed)
            {
                return;
            }

            _computeFunc = computeFunc;
            ApplyEvaluation(evaluation.finalValue, evaluation.dependencies);

            int passes = 1;
            while (_recomputeRequested && !_isDisposed)
            {
                _recomputeRequested = false;

                if (++passes > MaxEvaluationPasses)
                {
                    throw new InvalidOperationException(
                        $"Computed signal was invalidated during its own evaluation more than {MaxEvaluationPasses} times in a row");
                }

                evaluation = Evaluate(_computeFunc, requireDependencies: false);

                if (_isDisposed)
                {
                    return;
                }

                ApplyEvaluation(evaluation.finalValue, evaluation.dependencies);
            }
        }

        private (T finalValue, HashSet<ISignal> dependencies) Evaluate(Func<T> computeFunc, bool requireDependencies)
        {
            var pendingDependencies = new HashSet<ISignal>();
            _pendingDependencies = pendingDependencies;
            _recomputeRequested = false;
            _isEvaluating = true;
            SignalDependencyTracker.Begin(this);

            try
            {
                var finalValue = computeFunc();

                if (requireDependencies && pendingDependencies.Count == 0)
                {
                    throw new InvalidOperationException("Computed signal must depend on at least one signal");
                }

                return (finalValue, pendingDependencies);
            }
            finally
            {
                SignalDependencyTracker.End();
                _pendingDependencies = null;
                _isEvaluating = false;
            }
        }

        private void ApplyEvaluation(T finalValue, HashSet<ISignal> dependencies)
        {
            // An evaluation that read no signal keeps the previous dependencies, so the signal can still recompute later.
            if (dependencies.Count > 0)
            {
                ReplaceDependencies(dependencies);
            }

            bool isDifferent = !EqualityComparer<T>.Default.Equals(_value, finalValue);
            _value = finalValue;

            NotifyListeners(isDifferent);
        }

        /// <summary>
        /// Invokes OnUpdated and, if the value changed, OnChanged. Signals read by the handlers are not tracked as
        /// dependencies of any computed signal that is currently evaluating.
        /// </summary>
        private void NotifyListeners(bool isDifferent)
        {
            SignalDependencyTracker.BeginUntracked();

            try
            {
                OnUpdated?.Invoke();
                if (isDifferent) OnChanged?.Invoke();
            }
            finally
            {
                SignalDependencyTracker.End();
            }
        }

        private void ClearDependencies()
        {
            foreach (var dependency in _dependencies)
            {
                dependency.OnUpdated -= Recompute;
            }

            _dependencies.Clear();
        }

        private void ThrowIfDisposed()
        {
            if (_isDisposed)
            {
                throw new ObjectDisposedException(nameof(Signal<T>));
            }
        }
    }
}
