using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;

// Spawns the chosen character prefab. Only one character exists in the scene at a time.
// Swapping destroys the old one and spawns the new one in the same spot.
//
// Camera: instead of re-pointing the Cinemachine camera at each new character, the
// camera follows ONE persistent "CameraTarget" object in the scene. This script
// parents that object to whichever character is active and tells the character's
// ThirdPersonController to use it as its camera pivot. This works on any Cinemachine version.
//
// For now, number keys (1, 2, 3...) switch characters so you can test quickly.
// Later, a real character-select menu just needs to call SelectCharacter(index).
public class CharacterSelector : MonoBehaviour
{
    [Header("Characters")]
    [Tooltip("Drag your character prefabs in here. Element 0 is key 1, element 1 is key 2, etc.")]
    public GameObject[] characterPrefabs;
    public int startingIndex = 0;

    [Header("Scene References")]
    [Tooltip("An empty GameObject marking where the first character appears.")]
    public Transform spawnPoint;
    [Tooltip("An empty GameObject in the scene that PlayerFollowCamera follows. This script moves it onto each new character.")]
    public Transform cameraTarget;

    [Header("Testing")]
    public bool enableNumberKeyHotkeys = true;

    public GameObject CurrentCharacter { get; private set; }

    private int currentIndex = -1;

    void Start()
    {
        SelectCharacter(startingIndex);
    }

    void Update()
    {
        if (!enableNumberKeyHotkeys) return;

        var kb = Keyboard.current;
        if (kb == null) return;

        for (int i = 0; i < characterPrefabs.Length && i < 9; i++)
        {
            Key key = (Key)((int)Key.Digit1 + i);
            if (kb[key].wasPressedThisFrame)
            {
                SelectCharacter(i);
            }
        }
    }

    public void SelectCharacter(int index)
    {
        if (index < 0 || index >= characterPrefabs.Length || characterPrefabs[index] == null)
        {
            Debug.LogWarning($"CharacterSelector: no prefab assigned at index {index}.");
            return;
        }

        // Already playing this character
        if (index == currentIndex && CurrentCharacter != null) return;

        Vector3 position = spawnPoint != null ? spawnPoint.position : Vector3.zero;
        Quaternion rotation = spawnPoint != null ? spawnPoint.rotation : Quaternion.identity;
        bool isFirstSpawn = CurrentCharacter == null;

        if (!isFirstSpawn)
        {
            // Swap in place: the new character appears where the old one was standing
            position = CurrentCharacter.transform.position;
            rotation = CurrentCharacter.transform.rotation;

            // Detach the camera target first, or it would be destroyed along with the old character
            if (cameraTarget != null) cameraTarget.SetParent(null, true);

            // Deactivate first so the old character's PlayerInput lets go of the
            // keyboard/mouse immediately, before the new one tries to claim them.
            CurrentCharacter.SetActive(false);
            Destroy(CurrentCharacter);
        }

        CurrentCharacter = Instantiate(characterPrefabs[index], position, rotation);
        currentIndex = index;

        ThirdPersonController controller = CurrentCharacter.GetComponent<ThirdPersonController>();
        if (controller == null)
        {
            Debug.LogWarning("CharacterSelector: this prefab has no ThirdPersonController, so the camera can't be hooked up.");
            return;
        }

        if (cameraTarget == null)
        {
            Debug.LogWarning("CharacterSelector: assign the Camera Target slot, or the camera won't follow your character.");
            return;
        }

        // Put the shared camera target where this character's own camera pivot sits
        Transform ownPivot = controller.CinemachineCameraTarget != null
            ? controller.CinemachineCameraTarget.transform
            : CurrentCharacter.transform;

        cameraTarget.position = ownPivot.position;
        if (isFirstSpawn) cameraTarget.rotation = ownPivot.rotation; // otherwise keep the camera's current look direction
        cameraTarget.SetParent(CurrentCharacter.transform, true);

        // Tell the controller to rotate the shared target instead of its own pivot.
        // (Its Start() hasn't run yet, so it will pick this up.)
        controller.CinemachineCameraTarget = cameraTarget.gameObject;
    }
}