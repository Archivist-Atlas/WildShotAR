using ARLaserTag.Core;
using TMPro;
using UnityEngine;

namespace ARLaserTag.UI
{
    /// <summary>
    /// Automatically updates any TMP_Text component whenever the player switches language.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class LocalizedText : MonoBehaviour
    {
        [SerializeField] private string localizationKey;

        private TMP_Text _text;

        private void Awake()
        {
            _text = GetComponent<TMP_Text>();
        }

        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
            Refresh();
        }

        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
        }

        public void SetKey(string key)
        {
            localizationKey = key;
            Refresh();
        }

        public void Refresh()
        {
            if (_text == null) _text = GetComponent<TMP_Text>();
            if (_text != null && !string.IsNullOrEmpty(localizationKey))
            {
                _text.text = LocalizationManager.Get(localizationKey);
            }
        }

        private void HandleLanguageChanged(AppLanguage _)
        {
            Refresh();
        }
    }
}
