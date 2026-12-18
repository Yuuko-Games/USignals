using UnityEngine;

namespace USignals
{
    /// <summary>
    /// Toggles a GameObject's active state from a BoolSignalAsset.
    /// </summary>
    /// <remarks>
    /// The subscription lives from Awake to OnDestroy, not OnEnable to OnDisable, so the component keeps
    /// listening after it deactivates its own GameObject and can turn it back on.
    /// Awake does not run on a GameObject that starts inactive: in that case put this component on another,
    /// active GameObject and point Target at the one to toggle.
    /// </remarks>
    public class ActiveFromBoolSignal : MonoBehaviour
    {
        [Tooltip("Bool signal asset used as the active state source.")]
        [SerializeField] private BoolSignalAsset _source;
        [Tooltip("GameObject to toggle. Defaults to this GameObject when empty.")]
        [SerializeField] private GameObject _target;
        [Tooltip("Invert the signal value before applying it to GameObject.SetActive.")]
        [SerializeField] private bool _invert;
        [Tooltip("When true, updates only when the value changes; otherwise on every update.")]
        [SerializeField] private bool _useChangedEvent = true;

        private bool _isAwake;
        private bool _isBound;

        private GameObject Target => _target != null ? _target : gameObject;

        private void Awake()
        {
            _isAwake = true;
            Bind();
        }

        private void OnDestroy()
        {
            Unbind();
            _isAwake = false;
        }

        /// <summary>
        /// Swap the source signal asset at runtime.
        /// </summary>
        public void SetSource(BoolSignalAsset source)
        {
            if (ReferenceEquals(_source, source))
            {
                return;
            }

            Unbind();
            _source = source;

            if (_isAwake)
            {
                Bind();
            }
        }

        private void Bind()
        {
            if (_isBound || _source == null)
            {
                return;
            }

            if (_useChangedEvent)
            {
                _source.OnChanged += Apply;
            }
            else
            {
                _source.OnUpdated += Apply;
            }

            _isBound = true;
            Apply();
        }

        private void Unbind()
        {
            if (!_isBound)
            {
                return;
            }

            if (_source != null)
            {
                _source.OnChanged -= Apply;
                _source.OnUpdated -= Apply;
            }

            _isBound = false;
        }

        private void Apply()
        {
            if (_source == null)
            {
                return;
            }

            var active = _source.Value;
            if (_invert)
            {
                active = !active;
            }

            Target.SetActive(active);
        }
    }
}
