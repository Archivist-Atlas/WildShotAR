using System.Collections.Generic;
using ARLaserTag.Vision;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ARLaserTag.UI
{
    /// <summary>
    /// Draws live 2D computer-vision bounding boxes on the mobile HUD using a zero-GC UI pool.
    /// - Matched connected opponents: tactical RED/ORANGE frame + name & distance.
    /// - Unmatched bystanders: subtle GREY frame ("PASSANT").
    /// </summary>
    public class DetectionOverlayHUD : MonoBehaviour
    {
        [SerializeField] private PlayerDetectionManager detectionManager;
        [SerializeField] private RectTransform overlayContainer;
        [SerializeField] private TMP_FontAsset labelFont;
        [SerializeField] private int poolSize = 6;

        private readonly List<BoxElement> _pool = new List<BoxElement>();

        private class BoxElement
        {
            public RectTransform Root;
            public Image TopBorder;
            public Image BottomBorder;
            public Image LeftBorder;
            public Image RightBorder;
            public Image HeadLine;
            public TMP_Text Label;
        }

        private void Awake()
        {
            if (detectionManager == null) detectionManager = FindAnyObjectByType<PlayerDetectionManager>();
            if (overlayContainer == null) overlayContainer = GetComponent<RectTransform>();
            BuildPool();
        }

        private void OnEnable()
        {
            if (detectionManager != null)
            {
                detectionManager.OnDetectionsUpdated += RenderDetections;
            }
        }

        private void OnDisable()
        {
            if (detectionManager != null)
            {
                detectionManager.OnDetectionsUpdated -= RenderDetections;
            }
        }

        private void RenderDetections(IReadOnlyList<DetectedPerson> detections)
        {
            int count = detections != null ? detections.Count : 0;
            for (int i = 0; i < _pool.Count; i++)
            {
                BoxElement elem = _pool[i];
                if (i >= count)
                {
                    if (elem.Root.gameObject.activeSelf) elem.Root.gameObject.SetActive(false);
                    continue;
                }

                DetectedPerson det = detections[i];
                if (!elem.Root.gameObject.activeSelf) elem.Root.gameObject.SetActive(true);

                // Position directly in normalized viewport anchor coordinates (0..1)
                Rect vp = det.ViewportRect;
                elem.Root.anchorMin = new Vector2(vp.xMin, vp.yMin);
                elem.Root.anchorMax = new Vector2(vp.xMax, vp.yMax);
                elem.Root.offsetMin = Vector2.zero;
                elem.Root.offsetMax = Vector2.zero;

                Color frameColor = det.IsMatchedOpponent
                    ? new Color(1.0f, 0.25f, 0.20f, 0.92f)
                    : new Color(0.70f, 0.76f, 0.84f, 0.60f);

                elem.TopBorder.color = frameColor;
                elem.BottomBorder.color = frameColor;
                elem.LeftBorder.color = frameColor;
                elem.RightBorder.color = frameColor;

                elem.Label.color = det.IsMatchedOpponent ? new Color(1f, 0.40f, 0.30f, 1f) : new Color(0.82f, 0.86f, 0.92f, 0.85f);
                if (elem.HeadLine != null)
                {
                    elem.HeadLine.gameObject.SetActive(det.IsMatchedOpponent);
                }
                elem.Label.text = det.IsMatchedOpponent
                    ? $"{det.MatchedPlayerName} • {det.EstimatedDistanceMeters:F1}m"
                    : $"PASSANT ({Mathf.RoundToInt(det.Confidence * 100f)}%)";
            }
        }

        private void BuildPool()
        {
            if (overlayContainer == null) return;
            if (labelFont == null && TMP_Settings.instance != null) labelFont = TMP_Settings.defaultFontAsset;

            for (int i = 0; i < poolSize; i++)
            {
                GameObject boxGo = new GameObject($"DetBox_{i}", typeof(RectTransform));
                boxGo.transform.SetParent(overlayContainer, false);
                RectTransform root = boxGo.GetComponent<RectTransform>();

                BoxElement elem = new BoxElement
                {
                    Root = root,
                    TopBorder = CreateBorderEdge("Top", root, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), Vector2.zero),
                    BottomBorder = CreateBorderEdge("Bottom", root, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 4f)),
                    LeftBorder = CreateBorderEdge("Left", root, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(4f, 0f)),
                    RightBorder = CreateBorderEdge("Right", root, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-4f, 0f), Vector2.zero),
                    HeadLine = CreateBorderEdge("HeadSafetyLine", root, new Vector2(0f, 0.78f), new Vector2(1f, 0.78f), new Vector2(4f, -1.5f), new Vector2(-4f, 1.5f)),
                };
                elem.HeadLine.color = new Color(1.0f, 0.68f, 0.12f, 0.85f);
                elem.HeadLine.gameObject.SetActive(false);

                GameObject lblGo = new GameObject("Label", typeof(RectTransform));
                lblGo.transform.SetParent(root, false);
                RectTransform lblRt = lblGo.GetComponent<RectTransform>();
                lblRt.anchorMin = new Vector2(0f, 1f);
                lblRt.anchorMax = new Vector2(1f, 1f);
                lblRt.pivot = new Vector2(0.5f, 0f);
                lblRt.anchoredPosition = new Vector2(0f, 4f);
                lblRt.sizeDelta = new Vector2(120f, 28f);

                TextMeshProUGUI tmp = lblGo.AddComponent<TextMeshProUGUI>();
                tmp.fontSize = 18f;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.raycastTarget = false;
                if (labelFont != null) tmp.font = labelFont;
                elem.Label = tmp;

                boxGo.SetActive(false);
                _pool.Add(elem);
            }
        }

        private static Image CreateBorderEdge(
            string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            Image img = go.AddComponent<Image>();
            img.raycastTarget = false;
            return img;
        }
    }
}
