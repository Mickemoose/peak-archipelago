using TMPro;
using UnityEngine;

namespace Peak.AP
{
    internal struct RingTotals
    {
        public long Gain, Loss, SentGain, SentLoss;
        public bool Any => Gain != 0 || Loss != 0 || SentGain != 0 || SentLoss != 0;

        public void Add(int amount, bool sent)
        {
            if (sent)
            {
                if (amount > 0) SentGain += amount; else SentLoss -= (long)amount;
            }
            else
            {
                if (amount > 0) Gain += amount; else Loss -= (long)amount;
            }
        }

        public void Merge(RingTotals other)
        {
            Gain += other.Gain;
            Loss += other.Loss;
            SentGain += other.SentGain;
            SentLoss += other.SentLoss;
        }
    }

    internal sealed class RingDeltaDisplay
    {
        private const float GroupTime = 0.65f;
        private const float Lifetime = 1.15f;
        private RingTotals _pending;
        private RingTotals _shown;
        private TextMeshProUGUI _label;
        private RectTransform _anchor;
        private CanvasGroup _group;
        private float _started, _lastEvent, _nextText;
        private bool _visible;

        public void Add(RingTotals delta)
        {
            _pending.Merge(delta);
            _lastEvent = Time.unscaledTime;
        }

        public void Tick()
        {
            if (!_pending.Any && !_visible) return;
            float now = Time.unscaledTime;
            float age = now - _lastEvent;
            if (age >= Lifetime)
            {
                Clear();
                return;
            }

            var hud = GUIManager.instance;
            var meter = hud != null ? hud.bar : null;
            var bar = meter == null ? null : meter.staminaBarOutline != null ? meter.staminaBarOutline : meter.fullBar;
            if (bar == null || !bar.gameObject.activeInHierarchy) return;
            if (_label == null || _anchor != bar)
            {
                if (_label != null) Object.Destroy(_label.gameObject);
                Create(bar, hud);
                _visible = false;
            }

            if (_pending.Any && (now >= _nextText || !_visible))
            {
                if (!_visible || now - _started >= GroupTime)
                {
                    _shown = default;
                    _started = now;
                }
                _shown.Merge(_pending);
                _pending = default;
                string received = Format(_shown.Gain, _shown.Loss, "");
                string sent = Format(_shown.SentGain, _shown.SentLoss, "Sent ");
                _label.text = received.Length == 0 ? sent : sent.Length == 0 ? received : received + "\n" + sent;
                if (!_visible) _label.gameObject.SetActive(true);
                _visible = true;
                _nextText = now + 0.18f;
            }
            if (!_visible) return;
            _label.rectTransform.anchoredPosition = new Vector2(0f, 9f + 22f * Mathf.Clamp01((now - _started) / Lifetime));
            _group.alpha = Mathf.Clamp01((Lifetime - age) / 0.4f);
        }

        private static string Format(long gain, long loss, string prefix)
        {
            string up = gain > 0 ? $"{prefix}<color=#FFDF72>+{gain} {(gain == 1 ? "Ring" : "Rings")}</color>" : "";
            string down = loss > 0 ? $"{prefix}<color=#FF9C91>−{loss} {(loss == 1 ? "Ring" : "Rings")}</color>" : "";
            return up.Length == 0 ? down : down.Length == 0 ? up : up + "\n" + down;
        }

        private void Create(RectTransform bar, GUIManager hud)
        {
            _anchor = bar;
            var go = new GameObject("PeakPelago Ring Delta", typeof(RectTransform), typeof(CanvasGroup));
            go.layer = bar.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(bar, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(660f, 144f);
            _group = go.GetComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _label = go.AddComponent<TextMeshProUGUI>();
            if (hud.interactNameText != null) _label.font = hud.interactNameText.font;
            _label.fontSize = 27f;
            _label.fontStyle = FontStyles.Bold;
            _label.alignment = TextAlignmentOptions.Bottom;
            _label.raycastTarget = false;
            _label.maskable = false;
            _label.outlineColor = new Color32(44, 28, 31, 255);
            _label.outlineWidth = 0.18f;
        }

        public void Clear()
        {
            _pending = _shown = default;
            _visible = false;
            if (_label != null) _label.gameObject.SetActive(false);
        }
    }
}
