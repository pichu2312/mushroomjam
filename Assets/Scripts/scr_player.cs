using System;
using System.Collections;
using System.Collections.Generic;
using System.Numerics;
using Unity.VectorGraphics;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Scene = UnityEngine.SceneManagement.Scene;
using Vector3 = UnityEngine.Vector3;
using Vector2 = UnityEngine.Vector2;


[RequireComponent(typeof(Rigidbody2D))]
public class scr_player : MonoBehaviour
{
    [SerializeField] public bool DEBUG; 
    //Input actions
    public InputActionAsset Actions;
    private InputAction Move;
    private InputAction Jump;
    private InputAction Interact;

    //Refs to other objects
    public GameObject cameraObject;

    //Components
    public Rigidbody2D rigidbody;
    private CapsuleCollider2D collider;

    //Movement
    //Vector2 newPosition;
    float currentVelocity;
    [SerializeField] float cameraSpeed = 1f;
    [SerializeField] float maxCameraPush = 2f;


    //Values to change
    [SerializeField] float minAcceleration = 1f;
    [SerializeField] float maxAcceleration = 3f;
    [SerializeField] float walkAcceleration = 10f;

    [SerializeField] float maxSpeed = 6f;
    [SerializeField] float baseSprintSpeed = 4f;


    [SerializeField] float jumpAmount = 4f;
    [SerializeField] float minFriction = 1f;
    [SerializeField] float maxFriction = 3f;

    [SerializeField] float airFriction = 0.5f;

    [SerializeField] float distanceFromGround = 1f;
    [SerializeField] float jumpForce = 1.5f;

    [SerializeField] float turningModifier = 4f;
    [SerializeField] float overMaxSpeedModifier = 8f;

    //Mode
    //Jogging is the same as sprinting, except you go a bit faster
    public enum Mode
    {
        Idle, Walking, Sprinting
    }
    public Mode mode = Mode.Walking;


    public enum State
    {
        Default, Transition
    }

    public State state = State.Default;

    [SerializeField] float walkSpeed = 1f;

    //Dashing
    [SerializeField] float dashWindow; //Time in seconds the player has after pressing down on a key to press it again and repeat the process
    float dashKey;
    bool canDash = false;
        bool dashStarted = false;
    bool turning = false;






    //Jumping
    bool jump = false;
    bool jumpHeld = false;
    [SerializeField] private float fallLongMult = 0.85f;
    [SerializeField] private float fallShortMult = 1.55f;
    public LayerMask groundLayer;


    //Inputs
    Vector2 controlMoving;
    //Animations
    Animator animator;
    SpriteRenderer sprite;
    [SerializeField] List<RuntimeAnimatorController> animation = new List<RuntimeAnimatorController>();
    
    //Transition
    [SerializeField] public float transitionTime = 1f;
    private float currentTransitionTime;
    private int fadeDirection = 1;


    [SerializeField] public Image blackScreen; 
    string oldScene;

    string newScene = "Room_0";

    bool sceneLoaded;

    int entranceId;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Actions.Enable();

        //Assign inputactions
        Move = Actions.FindAction("Movement");
        Jump = Actions.FindAction("Jump");
        Interact = Actions.FindAction("Interact");


        //Assign components
        rigidbody = GetComponent<Rigidbody2D>();
        collider = GetComponent<CapsuleCollider2D>();
        animator = GetComponent<Animator>();
        sprite = GetComponent<SpriteRenderer>();


        //Load scenes
        SceneManager.LoadScene("Room_0");

    }

    // Update is called once per frame
    void Update()
    {
        //CameraControls();
        GatherInputs();
        switch (state)
        {
            case State.Transition: TransitionControl(); break;
        }

        //UpdateAnimation();
    }

    void FixedUpdate()
    {
        switch (state)
        {
            case State.Default: Movement(); break;
            case State.Transition: TransitionMovement(); break;
        }
    }

    private void CameraControls()
    {

        Vector3 playerPosition = transform.position;
        Vector3 cameraPosition = cameraObject.transform.position;
        Vector3 targetPosition = new Vector3(0,0,0);
        targetPosition = new Vector3 (playerPosition.x, playerPosition.y, cameraPosition.z);
        switch (mode)
        {
            case Mode.Idle:
            break;
            case Mode.Walking:
            case Mode.Sprinting:
            //targetPosition = playerPosition + new Vector3(playerPosition.x + maxCameraPush * Mathf.Sign(controlMoving.x),playerPosition.y + maxCameraPush * Mathf.Sign(rigidbody.linearVelocityY),0);
            break;
        }

        cameraObject.transform.position = Vector3.MoveTowards(cameraPosition, targetPosition, cameraSpeed);

    }

    private void GatherInputs()
    {
        //Left right stuff
        controlMoving = Move.ReadValue<UnityEngine.Vector2>();

        if (Move.WasPressedThisFrame())
        {
            /*timeWalking = 0;
            if (Math.Abs(controlMoving.x) < 0.1f)
            {
                mode = Mode.Walking;
            }
            */
            if (mode == Mode.Idle) {mode = Mode.Walking;}

            //Dash
            if (canDash && (dashKey == controlMoving.x))
            {
                //Check we're grounded for a dash
                if (IsGrounded())
                {
                    canDash = false;
                    dashStarted = true;
                    mode = Mode.Sprinting;
                }
            }
            else
            {
                canDash = true;
                dashKey = controlMoving.x;
                Invoke(nameof(EndDashWindow), dashWindow);
            }
        }


        //Jump stuff
        if (Jump.WasPressedThisFrame()) {
            bool grounded = IsGrounded();
            jump = grounded && Jump.WasPressedThisFrame();
            jumpHeld = true;
        }

        if (jumpHeld)
        {
            if (Jump.WasReleasedThisFrame())
            {
                jumpHeld = false;
            }
        }


    }

    private void EndDashWindow()
    {
        canDash = false;
    } 

    private void Movement()
    {

        HortizontalMovement();
        VerticalMovement();
        
        //Apply speed
        rigidbody.linearVelocityX = currentVelocity;
    }

    private void TransitionMovement()
    {
        VerticalMovement();
    }

    private void HortizontalMovement()
    {
                if (Mathf.Abs(controlMoving.x) < 0.1f)
        {
            //currentVelocity = Mathf.Round(Mathf.Lerp(rigidbody.linearVelocityX, 0f, friction * Time.deltaTime) * 100) / 100;

            if (Mathf.Abs(currentVelocity) > 0)
            {
                //Friction equal to
                float frictionTemp;
                frictionTemp = Mathf.Lerp(minFriction, maxFriction * 3, Math.Abs(currentVelocity)/maxSpeed);

                currentVelocity = Mathf.MoveTowards(rigidbody.linearVelocityX, 0f, frictionTemp * Time.fixedDeltaTime);

                // Stop tiny residual velocities
                if (Mathf.Abs(currentVelocity) < 0.05f)
                {
                    currentVelocity = 0f;
                    mode = Mode.Idle;
                }
                else if (Mathf.Abs(currentVelocity) < walkSpeed)
                {
                    mode = Mode.Walking;
                }
            }

        }
        else
        {
            //Update how long we've held a key for
            //timeWalking += Time.fixedDeltaTime;

            switch (mode)
            {
                case Mode.Walking:
                currentVelocity = Mathf.MoveTowards(rigidbody.linearVelocityX, Math.Sign(controlMoving.x) * walkSpeed, walkAcceleration * Time.fixedDeltaTime);
                break;
                case Mode.Sprinting:
                if (dashStarted) {rigidbody.linearVelocityX = Math.Sign(controlMoving.x) * baseSprintSpeed; dashStarted = false;}

                //Set up acceleration
                float accelerationTemp;
                accelerationTemp = Mathf.Lerp(maxAcceleration, minAcceleration, Math.Abs(currentVelocity)/maxSpeed);

                //If turning around, make acceleration higher
                if (Mathf.Sign(currentVelocity) != Mathf.Sign(controlMoving.x))
                {
                    accelerationTemp *= turningModifier; 
                    turning = true;  
                }
                else
                {
                    if (turning)
                    {
                        rigidbody.linearVelocityX = baseSprintSpeed * controlMoving.x;    
                    }

                    turning = false;       
                }

                //If character is above maxspeed and not in the air, make acceleration much higher to move them back towards the maxSpeed
                if ((Math.Abs(currentVelocity) > maxSpeed) && (rigidbody.linearVelocityY == 0))
                    {
                        accelerationTemp *= overMaxSpeedModifier;
                    }

                currentVelocity = Mathf.MoveTowards(rigidbody.linearVelocityX, Math.Sign(controlMoving.x) * maxSpeed, accelerationTemp * Time.fixedDeltaTime);
                break;
            }
        }
    }

    private void VerticalMovement()
    {
        if (jump)
        {
            rigidbody.linearVelocityY = jumpAmount;
            jump = false;

            //Add some speed too if we are sprinting 
            if (mode == Mode.Sprinting)
            {
                currentVelocity *= jumpForce;

            }
        }

        // Jumping High...
        if (jumpHeld && rigidbody.linearVelocityY > 0)
        {
            rigidbody.linearVelocityY += Physics2D.gravity.y * (fallLongMult - 1) * Time.fixedDeltaTime;
        }
        // Jumping Low...
        else if (!jumpHeld && rigidbody.linearVelocityY > 0)
        {
            rigidbody.linearVelocityY += Physics2D.gravity.y * (fallShortMult - 1) * Time.fixedDeltaTime;
        }
    }

    bool IsGrounded() {
        float halfColliderTransform = collider.size.x/2;
        return Physics2D.Raycast(transform.position + new Vector3(halfColliderTransform,0), Vector2.down, distanceFromGround, groundLayer) || 
        Physics2D.Raycast(transform.position - new Vector3(halfColliderTransform, 0), Vector2.down, distanceFromGround, groundLayer);
    }

    //This whole function is very inefficent, possibly change with time
    private void UpdateAnimation()
    {
        //Running and all
        if (controlMoving.x > 0.1f)
        {
            sprite.flipX = true;
        }
        else if (controlMoving.x < 0.1f)
        {
            sprite.flipX = true;
        }

        if (Math.Abs(currentVelocity) > 0)
        {
            switch (mode)
            {
                case Mode.Walking:
                    animator.runtimeAnimatorController = animation[1];

                break;
                case Mode.Sprinting:
                    animator.runtimeAnimatorController = animation[2];
                break;
            }
        }
        else
        {
            animator.runtimeAnimatorController = animation[0];
        }

        if (Math.Abs(rigidbody.linearVelocityY) > 0)
        {
            if (rigidbody.linearVelocityY > 0)
            {
                animator.runtimeAnimatorController = animation[3];
            }
            else
            {
                animator.runtimeAnimatorController = animation[4];
            }
        }

    }

    public void BeginTransition(string newScene, int entranceId)
    {
        oldScene = this.newScene;
        this.newScene = newScene;

        this.entranceId = entranceId;

        state = State.Transition;
        currentTransitionTime = 0;
        fadeDirection = 1;
        

        StartCoroutine(LoadNewScene());

    }

    //Darken the screen, load the next scene, then lighten it
    private void TransitionControl()
    {
        currentTransitionTime = Mathf.Clamp(currentTransitionTime + (fadeDirection * Time.deltaTime), 0, 1);
        blackScreen.color = new Color (0, 0, 0, Mathf.Lerp(0, 1, currentTransitionTime/transitionTime));

        //If the screen has just gone black, perform the transition
        if (currentTransitionTime == 1 && sceneLoaded)
        {
            //Begin fading back in
            fadeDirection = -1;
            
        }
        //If we've faded back in, return control to the player
        else if (currentTransitionTime == 0)
        {
            state = State.Default;
        }
    }

    IEnumerator LoadNewScene()
    {

        sceneLoaded = false;
        
        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(newScene);
        
        //Do some other stuff now the new scene is loaded
        asyncLoad.allowSceneActivation = false;

        
        // Wait until the screen has faded to black
        while (currentTransitionTime < 1f)
        {
            yield return null;
        }
        

        asyncLoad.allowSceneActivation = true;


        while ((!asyncLoad.isDone))
        {
            yield return null;
        }

        //Move the player character in the new scene
        scr_door[] doors = FindObjectsByType<scr_door>();

        foreach (scr_door door in doors)
        {
            if (door.entranceId == entranceId)
            {
                transform.position = door.transform.position;
                break;
            }
        }

        sceneLoaded = true;
    }


}
