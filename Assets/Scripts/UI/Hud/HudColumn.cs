using UnityEngine;

/// <summary>
/// Stacks the HUD rows in the top-left corner (health, coins, tears, Blue Sight, fragments) with
/// no gaps: a row whose content is hidden (e.g. Blue Sight before Pip has learned it) takes no
/// space, so the rows that ARE shown always sit neatly one under the other.
/// </summary>
public class HudColumn : MonoBehaviour
{
    [SerializeField, Tooltip("Rows from top to bottom. Each one's own height is used.")]
    private RectTransform[] rows;
    [SerializeField] private Vector2 topLeft = new Vector2(8f, -8f);
    [SerializeField, Min(0f)] private float spacing = 4f;

    private void LateUpdate()
    {
        float y = topLeft.y;
        foreach (RectTransform row in rows)
        {
            if (row == null)
                continue;
            var element = row.GetComponent<PlayerHudElement>();
            if (element != null && !element.ContentVisible)
                continue;
            row.anchoredPosition = new Vector2(topLeft.x, y);
            y -= row.rect.height + spacing;
        }
    }
}
