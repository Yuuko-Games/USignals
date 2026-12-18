using TMPro;
using UnityEngine;

namespace USignals
{
    /// <summary>
    /// Binds a TMP_Text to a SignalAsset and updates its text when the signal changes.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class TMPTextSignalBinder : MonoBehaviour
    {
        [Tooltip("Signal asset used as a data source for the text.")]
        [SerializeField] private SignalAssetBase _source;
        [Tooltip("String.Format pattern. Use {0} to insert the signal value.")]
        [SerializeField] private string _format = "{0}";
        [Tooltip("When true, updates only when the value changes; otherwise on every update.")]
        [SerializeField] private bool _useChangedEvent = true;

        private TMP_Text _text;
        private bool _isEnabled;
        private bool _isBound;

        private void Awake()
        {
            _text = GetComponent<TMP_Text>();
        }

        private void OnEnable()
        {
            _isEnabled = true;
            Bind();
        }

        private void OnDisable()
        {
            _isEnabled = false;
            Unbind();
        }

        /// <summary>
        /// Swap the source signal asset at runtime.
        /// </summary>
        public void SetSource(SignalAssetBase source)
        {
            if (ReferenceEquals(_source, source))
            {
                return;
            }

            Unbind();
            _source = source;

            if (_isEnabled)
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

            if (_text == null)
            {
                _text = GetComponent<TMP_Text>();
            }

            if (_useChangedEvent)
            {
                _source.OnChanged += UpdateText;
            }
            else
            {
                _source.OnUpdated += UpdateText;
            }

            _isBound = true;
            UpdateText();
        }

        private void Unbind()
        {
            if (!_isBound)
            {
                return;
            }

            if (_source != null)
            {
                _source.OnChanged -= UpdateText;
                _source.OnUpdated -= UpdateText;
            }

            _isBound = false;
        }

        private void UpdateText()
        {
            if (_text == null || _source == null)
            {
                return;
            }

            _text.text = string.Format(_format, _source.ValueAsString);
        }
    }
}
