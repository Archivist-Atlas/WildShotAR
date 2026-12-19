using ARLaserTag.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ARLaserTag.UI
{
    /// <summary>
    /// Displays a single clean 2-line player entry inside the Pause/Menu players list:
    /// - Line 1: Optional Host Server rack icon (NO "[HÔTE]" text!) + player name.
    /// - Line 2: Clean separated alive status, health points & eliminations.
    /// </summary>
    public class PausePlayerRowUI : MonoBehaviour
    {
        [SerializeField] private Image hostServerIcon;
        [SerializeField] private TMP_Text playerNameText;
        [SerializeField] private TMP_Text playerStatsText;

        public void Bind(PlayerListRowData data)
        {
            if (hostServerIcon != null)
            {
                hostServerIcon.gameObject.SetActive(data.IsHost);
            }

            if (playerNameText != null)
            {
                Vector2 min = playerNameText.rectTransform.offsetMin;
                min.x = data.IsHost ? 52f : 14f;
                playerNameText.rectTransform.offsetMin = min;

                string roleSuffix = data.IsLocal ? " (Vous)" : "";
                playerNameText.text = $"{data.PlayerName}{roleSuffix}";
            }

            if (playerStatsText != null)
            {
                playerStatsText.text = data.IsAlive
                    ? $"<color=#38E888>EN VIE</color>  •  <color=#FFD84D>{data.Health} PV</color>  •  {data.Eliminations} élim."
                    : $"<color=#FF5555>ÉLIMINÉ</color>  •  {data.Eliminations} élim.";
            }
        }
    }
}
