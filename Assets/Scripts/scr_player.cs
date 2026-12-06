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
using Unity.Cinemachine;
using Unity.Collections;


[RequireComponent(typeof(Rigidbody2D))]
public class scr_player : MonoBehaviour
{
    [SerializeField] public bool DEBUG; 
    //Input actions
    public InputActionAsset Actions;
    private InputAction Move;
    private InputAction Jump;
    private InputAction Interact;
    private InputAction Crouch;

    //Refs to other objects
    public GameObject cameraObject;
    public GameObject cinemachineCamera;
    private CinemachineConfiner2D cinemachineConfiner;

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
        Idle, Crouching, Crawling, Walking, Sprinting
    }
    public Mode mode = Mode.Walking;


    public enum State
    {
        Default, Transition
    }

    public State state = State.Default;

    [SerializeField] float walkSpeed = 1f;
    [SerializeField] float crawlSpeed = 1f;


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
    [SerializeField] public LayerMask groundLayer;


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

    int entranceId = -1;

    //Special abilities
    [SerializeField] bool chargeJump;

     [SerializeField] float chargeMax = 3;
     [SerializeField] float timeToMaxJump = 2;
     float currentChargeTime = 0;
     float superJumpAmount = 0;
    


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Actions.Enable();

        //Assign inputactions
        Move = Actions.FindAction("Movement");
        Jump = Actions.FindAction("Jump");
        Interact = Actions.FindAction("Interact");
        Crouch = Actions.FindAction("Crouch");


        //Assign components
        rigidbody = GetComponent<Rigidbody2D>();
        collider = GetComponent<CapsuleCollider2D>();
        animator = GetComponent<Animator>();
        sprite = GetComponent<SpriteRenderer>();

        //And those from other places
        cinemachineConfiner = cinemachineCamera.GetComponent<CinemachineConfiner2D>();

        //Load scenes
        StartCoroutine(LoadNewScene());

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

        if (mode == Mode.Crawling || mode == Mode.Crouching)
        {
            transform.localScale = new Vector3(2, 1, 1);
        }
        else
        {
            transform.localScale = new Vector3(2, 2, 1);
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

    private void HandleCrouching()
    {
        //Crouching
        if (Crouch.IsPressed())
        {

            if (controlMoving.x != 0)
            {
                mode = Mode.Crawling;
            }
            else
            {   
                mode = Mode.Crouching;
            }
        }
        else if (Crouch.WasReleasedThisFrame())
        {
            ResetMovementMode();
        }
    }

    private void HandleWalkingAndSprinting()
    {
        if (Move.WasPressedThisFrame())
        {
            if (mode == Mode.Idle) {mode = Mode.Walking;}

            //Check if we can start dashing
            if (canDash && (dashKey == controlMoving.x) && (mode == Mode.Walking))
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
    }

    private void HandleJumping()
    {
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


    private void HandleChargeJump()
    {
        if (chargeJump)
        {
            if (Crouch.WasPressedThisFrame())
            {
                currentChargeTime = 0;
            }
            else if (Crouch.IsPressed())
            {
                currentChargeTime += Time.deltaTime;
            }
             
            if (jump)
            {
                superJumpAmount = Mathf.Lerp(0, chargeMax, currentChargeTime/timeToMaxJump);
            }
        }
    }


    private void GatherInputs()
    {
        //Left right stuff
        controlMoving = Move.ReadValue<UnityEngine.Vector2>();

        HandleCrouching();
        //No need to handle sprinting if we are crawling or crouching
        if (mode != Mode.Crawling && mode != Mode.Crouching)
        {
            HandleWalkingAndSprinting();
        }
        HandleJumping();


        //Special abilites!
        HandleChargeJump();

    }

    private void EndDashWindow()
    {
        canDash = false;
    } 

    private void Movement()
    {

        HorizontalMovement();
        VerticalMovement();
        
        //Apply speed
        rigidbody.linearVelocityX = currentVelocity;
    }

    private void TransitionMovement()
    {
        VerticalMovement();
    }

    private void ResetMovementMode()
    {
        float spd = Mathf.Abs(currentVelocity);

        if (Mathf.Abs(currentVelocity) < 0.05f)
        {
            currentVelocity = 0;
            mode = Mode.Idle;
        }
        else if (spd < walkSpeed)
        {
            mode = Mode.Walking;
        }
        else
        {
            mode = Mode.Sprinting;
        }
    }

    private void HorizontalMovement()
    {
        if (Mathf.Abs(controlMoving.x) < 0.1f)
        {
            HandleHorizontalFriction();
            return;
        }

        switch (mode)
        {
            case Mode.Walking:
                HandleWalking();
                break;

            case Mode.Crawling:
                HandleCrawling();
                break;

            case Mode.Sprinting:
                HandleSprinting();
                break;
        }
    }

    // --------------------
    // FRICTION
    // --------------------

    private void HandleHorizontalFriction()
    {
        if (Mathf.Abs(currentVelocity) <= 0f)
            return;

        float friction = Mathf.Lerp(
            minFriction,
            maxFriction * 3,
            Mathf.Abs(currentVelocity) / maxSpeed
        );

        currentVelocity = Mathf.MoveTowards(
            rigidbody.linearVelocityX,
            0f,
            friction * Time.fixedDeltaTime
        );

        ResetMovementMode();
    }

    // --------------------
    // WALKING
    // --------------------

    private void HandleWalking()
    {
        if (Mathf.Abs(currentVelocity) > walkSpeed)
        {
            currentVelocity = Mathf.MoveTowards(
                rigidbody.linearVelocityX,
                Mathf.Sign(controlMoving.x) * walkSpeed,
                walkAcceleration * Time.fixedDeltaTime
            );
        }
        else
        {
            currentVelocity = walkSpeed * Mathf.Sign(controlMoving.x);
        }

    }

    // --------------------
    // CRAWLING
    // --------------------

    private void HandleCrawling()
    {
        //Reduce the acceleration down if so, so we don't just stop
        if (Mathf.Abs(currentVelocity) > crawlSpeed)
        {
            currentVelocity = Mathf.MoveTowards(
                rigidbody.linearVelocityX,
                Mathf.Sign(controlMoving.x) * crawlSpeed,
                walkAcceleration * Time.fixedDeltaTime
            );
        }
        else
        {
            currentVelocity = crawlSpeed * Mathf.Sign(controlMoving.x);
        }


    }

    // --------------------
    // SPRINTING
    // --------------------

    private void HandleSprinting()
    {
        HandleSprintStart();

        float acceleration = CalculateSprintAcceleration();

        HandleSprintTurning(ref acceleration);

        HandleOverSpeed(ref acceleration);

        currentVelocity = Mathf.MoveTowards(
            rigidbody.linearVelocityX,
            Mathf.Sign(controlMoving.x) * maxSpeed,
            acceleration * Time.fixedDeltaTime
        );
    }

    private void HandleSprintStart()
    {
        if (!dashStarted)
            return;

        rigidbody.linearVelocityX = Mathf.Sign(controlMoving.x) * baseSprintSpeed;
        dashStarted = false;
    }

    private float CalculateSprintAcceleration()
    {
        return Mathf.Lerp(
            maxAcceleration,
            minAcceleration,
            Mathf.Abs(currentVelocity) / maxSpeed
        );
    }

    private void HandleSprintTurning(ref float acceleration)
    {
        if (Mathf.Sign(currentVelocity) != Mathf.Sign(controlMoving.x))
        {
            acceleration *= turningModifier;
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
    }

    private void HandleOverSpeed(ref float acceleration)
    {
        if (Mathf.Abs(currentVelocity) > maxSpeed &&
            rigidbody.linearVelocityY == 0)
        {
            acceleration *= overMaxSpeedModifier;
        }
    }

    private void VerticalMovement()
    {
        if (jump)
        {
            rigidbody.linearVelocityY = jumpAmount;
            if (superJumpAmount > 1) {rigidbody.linearVelocityY *= superJumpAmount; superJumpAmount = 0;}
            jump = false;

            //Add some speed too if we are sprinting 
            if (mode == Mode.Sprinting)
            {
                currentVelocity *= jumpForce;

            }
        }


        float fallMult = fallShortMult;

        // Jumping High...
        if (jumpHeld && rigidbody.linearVelocityY > 0)
        {
            fallMult = fallLongMult;
        }
        // Jumping Low...
        else if (!jumpHeld && rigidbody.linearVelocityY > 0)
        {
            fallMult = fallShortMult;
        }

        if (mode == Mode.Crawling || mode == Mode.Crouching)
        {
            fallMult = fallShortMult * 2;
        }

        rigidbody.linearVelocityY += Physics2D.gravity.y * (fallMult - 1) * Time.fixedDeltaTime;
    }

    bool IsGrounded() {
        Bounds bounds = collider.bounds;

        Vector2 left = new Vector2(bounds.min.x, bounds.min.y);
        Vector2 right = new Vector2(bounds.max.x, bounds.min.y);
        if (DEBUG )
        {
            Debug.DrawRay(left, Vector2.down * distanceFromGround, Color.red);
            Debug.DrawRay(right, Vector2.down * distanceFromGround, Color.blue);
        }


        return Physics2D.Raycast(left, Vector2.down, distanceFromGround, groundLayer) || 
        Physics2D.Raycast(right, Vector2.down, distanceFromGround, groundLayer);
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
        


        
        // Wait until the screen has faded to black
        if (state == State.Transition)
        {
            //Do some other stuff now the new scene is loaded
            asyncLoad.allowSceneActivation = false;

            while (currentTransitionTime < 1f)
            {
                yield return null;
            }
        }

        

        asyncLoad.allowSceneActivation = true;


        while ((!asyncLoad.isDone))
        {
            yield return null;
        }

        SetUpNewScene();

        sceneLoaded = true;
    }

    private void SetUpNewScene() 
    {
        //Move the player character in the new scene
        if (entranceId != -1)
        {
            scr_door[] doors = FindObjectsByType<scr_door>();

            foreach (scr_door door in doors)
            {
                if (door.entranceId == entranceId)
                {
                    transform.position = door.transform.position;
                    break;
                }
            }
        }


        SetNewCameraBounds();

    }

    private void SetNewCameraBounds()
    {
        //Get the level and set the camera up for it
        PolygonCollider2D boundingBox = FindAnyObjectByType<PolygonCollider2D>();
        cinemachineConfiner.BoundingShape2D = boundingBox;
    }

}
