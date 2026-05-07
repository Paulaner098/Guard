using UnityEngine;
using Photon.Pun;
using Photon.Realtime;

public class PlayerController : MonoBehaviourPunCallbacks, IPunObservable
{
    [Header("Movement")]
    private CharacterController characterController;
    private Vector3 velocity;
    private float moveSpeed = 5f;
    private float sprintSpeed = 8f;
    private float currentSpeed;
    private float jumpForce = 5f;
    private float groundDrag = 5f;
    private float airDrag = 2f;

    [Header("Camera")]
    private Camera playerCamera;
    private float mouseSensitivity = 2f;
    private float xRotation = 0f;
    private const float maxLookAngle = 90f;

    [Header("Player Stats")]
    private float currentHealth;
    private float maxHealth = 100f;
    private float armor = 0f;
    private float armorDamageReduction = 0.25f;
    private int kills = 0;
    private int deaths = 0;

    [Header("Combat")]
    private bool isAlive = true;
    private bool isGrounded;
    private float groundDistance = 0.4f;
    private LayerMask groundLayer;

    [Header("Networking")]
    private int selectedCharacterIndex = 0;
    private bool hasSpawned = false;

    private void Start()
    {
        if (!photonView.IsMine)
            return;

        characterController = GetComponent<CharacterController>();
        playerCamera = GetComponentInChildren<Camera>();
        groundLayer = LayerMask.GetMask("Ground");
        
        SetupCharacter();
        Cursor.lockState = CursorLockMode.Locked;
    }

    private void SetupCharacter()
    {
        CharacterData charData = CharacterDatabase.Instance.GetCharacter(selectedCharacterIndex);
        if (charData == null) return;

        maxHealth = charData.maxHealth;
        currentHealth = maxHealth;
        armor = charData.armor;
        moveSpeed = charData.moveSpeed;
        sprintSpeed = charData.sprintSpeed;
        jumpForce = charData.jumpForce;

        gameObject.name = $"{charData.characterName} (Team {GetComponent<TeamAssignment>()?.teamId})";
    }

    private void Update()
    {
        if (!photonView.IsMine || !isAlive)
            return;

        HandleInput();
        HandleMovement();
        HandleCamera();
    }

    private void HandleInput()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
            Cursor.lockState = CursorLockMode.None;
        
        if (Input.GetMouseButtonDown(0))
            Cursor.lockState = CursorLockMode.Locked;
    }

    private void HandleMovement()
    {
        isGrounded = Physics.CheckSphere(transform.position - Vector3.up * groundDistance, 0.3f, groundLayer);

        float horizontal = Input.GetAxis("Horizontal");
        float vertical = Input.GetAxis("Vertical");
        bool isSprinting = Input.GetKey(KeyCode.LeftShift) && isGrounded;

        currentSpeed = isSprinting ? sprintSpeed : moveSpeed;
        Vector3 move = (transform.forward * vertical + transform.right * horizontal) * currentSpeed;

        if (isGrounded)
        {
            velocity.y = -2f;
            if (Input.GetKeyDown(KeyCode.Space))
                velocity.y = jumpForce;
            characterController.Move(move * Time.deltaTime);
            Physics.gravity = Physics.gravity;
        }
        else
        {
            velocity.y += Physics.gravity.y * Time.deltaTime;
            characterController.Move((move + velocity) * Time.deltaTime);
        }
    }

    private void HandleCamera()
    {
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

        transform.Rotate(Vector3.up * mouseX);
        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -maxLookAngle, maxLookAngle);
        playerCamera.transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }

    public void TakeDamage(float damage, string attackerName)
    {
        if (!isAlive) return;

        float finalDamage = damage * (1f - (armor * armorDamageReduction));
        currentHealth -= finalDamage;

        if (currentHealth <= 0)
            Die(attackerName);
    }

    private void Die(string killerName)
    {
        isAlive = false;
        deaths++;
        characterController.enabled = false;
        GetComponent<Rigidbody>().isKinematic = false;
        gameObject.SetActive(false);

        photonView.RPC("RPC_OnPlayerDeath", RpcTarget.AllBuffered, killerName);
    }

    [PunRPC]
    void RPC_OnPlayerDeath(string killerName)
    {
        Debug.Log($"{gameObject.name} was killed by {killerName}");
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(transform.position);
            stream.SendNext(transform.rotation);
            stream.SendNext(currentHealth);
            stream.SendNext(isAlive);
        }
        else
        {
            Vector3 syncPosition = (Vector3)stream.ReceiveNext();
            Quaternion syncRotation = (Quaternion)stream.ReceiveNext();
            float syncHealth = (float)stream.ReceiveNext();
            bool syncAlive = (bool)stream.ReceiveNext();

            if (!photonView.IsMine)
            {
                transform.position = syncPosition;
                transform.rotation = syncRotation;
                currentHealth = syncHealth;
                isAlive = syncAlive;
            }
        }
    }

    public int GetKills() => kills;
    public int GetDeaths() => deaths;
    public float GetHealth() => currentHealth;
    public float GetMaxHealth() => maxHealth;
    public bool IsAlive() => isAlive;
}
