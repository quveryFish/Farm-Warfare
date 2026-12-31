using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Показує модель лише власникові (руки від першої особи) або лише всім іншим (тіло гравця).
// Рішення приймається окремо для кожної камери, тож інші гравці бачитимуть тіло, а не руки в повітрі.
public class ViewerFilter : MonoBehaviour
{
    private readonly List<Renderer> parts = new List<Renderer>();
    private Camera owner;
    private bool ownerOnly;
    private bool applied;
    private bool shown;

    public static ViewerFilter Add(GameObject target, Camera owner, bool ownerOnly)
    {
        var filter = target.AddComponent<ViewerFilter>();
        filter.owner = owner;
        filter.ownerOnly = ownerOnly;
        filter.Refresh();
        return filter;
    }

    // Викликати, коли в моделі з'явилися нові частини
    public void Refresh()
    {
        GetComponentsInChildren(true, parts);
        applied = false;
        // Тінь відкидає тіло, а не руки перед камерою
        if (!ownerOnly) return;
        foreach (Renderer part in parts) part.shadowCastingMode = ShadowCastingMode.Off;
    }

    private void OnEnable()
    {
        applied = false;
        RenderPipelineManager.beginCameraRendering += BeforeCamera;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        Apply(true);
    }

    private void BeforeCamera(ScriptableRenderContext context, Camera viewer)
    {
        bool show = viewer == owner == ownerOnly;
        if (!applied || show != shown) Apply(show);
    }

    private void Apply(bool show)
    {
        applied = true;
        shown = show;
        foreach (Renderer part in parts)
        {
            if (part == null) continue;
            if (ownerOnly) part.forceRenderingOff = !show;
            // Власник не бачить свого тіла, але бачить його тінь
            else part.shadowCastingMode = show ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
        }
    }
}
