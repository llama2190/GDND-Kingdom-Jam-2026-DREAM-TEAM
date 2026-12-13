
using UnityEngine;

public class CameraMovement : MonoBehaviour
{
    [Header("Target")]
    public Transform playerOne;

    [Header("Camera Settings")]
    public float smoothSpeed = 3f;
    public float horizontalDeadZone = 3f;
    public float verticalDeadZone = 2f;

    [Header("Camera Position")]
    public float cameraZ = -10f;

    private Vector3 targetPosition;

    private void LateUpdate()
    {
        if (playerOne == null)
            return;

        Vector3 cameraPosition = transform.position;
        Vector3 playerPosition = playerOne.position;

        float targetX = cameraPosition.x;
        float targetY = cameraPosition.y;

        float differenceX = playerPosition.x - cameraPosition.x;
        float differenceY = playerPosition.y - cameraPosition.y;

        // Only follow horizontally near the screen edges.
        if (Mathf.Abs(differenceX) > horizontalDeadZone)
        {
            targetX = playerPosition.x -
                Mathf.Sign(differenceX) * horizontalDeadZone;
        }

        // Only follow vertically near the screen edges.
        if (Mathf.Abs(differenceY) > verticalDeadZone)
        {
            targetY = playerPosition.y -
                Mathf.Sign(differenceY) * verticalDeadZone;
        }

        targetPosition = new Vector3(
            targetX,
            targetY,
            cameraZ
        );

        transform.position = Vector3.Lerp(
            cameraPosition,
            targetPosition,
            smoothSpeed * Time.deltaTime
        );
    }
}
