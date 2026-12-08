using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Rejestruje wypieczony zasób NavMeshData dla areny (działa w Edit Mode, Play Mode oraz po zbudowaniu gry).
/// </summary>
[ExecuteAlways]
public class ArenaNavMeshHolder : MonoBehaviour
{
    [Tooltip("Wypieczony zasób NavMeshData dla podłogi i przeszkód areny.")]
    public NavMeshData navMeshData;

    private NavMeshDataInstance _navMeshInstance;

    private void OnEnable()
    {
        ApplyNavMesh();
    }

    private void OnDisable()
    {
        if (_navMeshInstance.valid)
            _navMeshInstance.Remove();
    }

    public void ApplyNavMesh()
    {
        if (_navMeshInstance.valid)
            _navMeshInstance.Remove();

        if (navMeshData != null)
            _navMeshInstance = NavMesh.AddNavMeshData(navMeshData, transform.position, transform.rotation);
    }
}
