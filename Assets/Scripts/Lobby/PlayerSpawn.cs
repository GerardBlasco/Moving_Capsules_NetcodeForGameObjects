using Unity.Netcode;
using UnityEngine;

public class PlayerSpawn : NetworkBehaviour
{
    [SerializeField] private Transform spawnPoint;

    private bool isOccupied = false;

    public void SetAsOccupied(Transform playerTransform)
    {
        playerTransform.position = spawnPoint.position;
        isOccupied = true;
    }

    public bool IsOccupied()
    {
        return isOccupied;
    }
}
