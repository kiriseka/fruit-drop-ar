using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Keeps the ends of a pill half circles whatever its height: the corners of a sliced sprite have a fixed size, and a
/// box lower than two of them would squash them. Added by <see cref="UiBuilder.NewPill"/>.
/// </summary>
[RequireComponent(typeof(Image))]
public class RoundEnds : MonoBehaviour
{
    void OnEnable()
    {
        Fit();
    }

    void OnRectTransformDimensionsChange()
    {
        Fit();
    }

    void Fit()
    {
        var image = GetComponent<Image>();
        var rect = ((RectTransform)transform).rect;
        float size = Mathf.Min(rect.width, rect.height);
        if (image == null || image.sprite == null || size <= 1f)
            return;

        // The corners take up half the sprite each.
        float corners = 2f * image.sprite.border.x / image.sprite.pixelsPerUnit * 100f;
        image.pixelsPerUnitMultiplier = Mathf.Max(0.01f, corners / size);
    }
}
