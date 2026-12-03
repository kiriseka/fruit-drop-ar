using UnityEngine;

/// <summary>
/// Keeps a flat picture turned to the camera, such as the icon inside a power-up, however its parent spins.
/// </summary>
public class Billboard : MonoBehaviour
{
    Camera m_Camera;

    void LateUpdate()
    {
        if (m_Camera == null)
            m_Camera = Camera.main;

        if (m_Camera != null)
            transform.rotation = Quaternion.LookRotation(transform.position - m_Camera.transform.position, m_Camera.transform.up);
    }
}
