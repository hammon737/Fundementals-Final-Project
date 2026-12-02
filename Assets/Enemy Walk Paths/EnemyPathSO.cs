using UnityEngine;

[CreateAssetMenu(fileName = "EnemyPathConfig", menuName = "New EnemyPathConfig")]
// Stores a waypoint prefab and movement speed as reusable enemy patrol data.
public class EnemyPathSO : ScriptableObject
{
    [SerializeField] Transform pathPrefab;
    [SerializeField] float enemyMoveSpeed = 5f;

    public Transform GetStartingWaypoint()
    {
        // The first child in the prefab is the patrol's reset and initial position.
        return pathPrefab.GetChild(0);
    }

    public float GetEnemyMoveSpeed()
    {
        return enemyMoveSpeed;
    }

    public Transform[] GetWaypoints()
    {
        // Copy the prefab children into a snapshot that movement code can reuse each frame.
        Transform[] waypoints = new Transform[pathPrefab.childCount];

        for (int i = 0; i < pathPrefab.childCount; i++)
        {
            waypoints[i] = pathPrefab.GetChild(i);
        }

        return waypoints;
    }

}
