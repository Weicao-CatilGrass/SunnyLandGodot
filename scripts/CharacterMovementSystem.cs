 using System;
using Godot;

namespace SunnyLand.scripts;

public partial class CharacterMovementSystem : Node2D
{
    [Export] private CharacterBody2D _rootNode;
    [Export] private AnimatedSprite2D _sprite;
    
    [ExportGroup("Movement")]
    // Movement & Motion => Move / MoveWithGravity
    [Export(PropertyHint.Range, "0.01, 10")] public float MotionChangeSpeed = 3;
    [Export] public bool SnapX = true;
    [Export] public bool SnapY;
    public float TargetMotionX;
    public float TargetMotionY;
    public float CurrentMotionX;
    public float CurrentMotionY;
    
    [ExportSubgroup("Flip")]
    // Movement & Flip
    [Export] public bool FlipHAuto = true;
    [Export] public bool FlipVAuto;
    
    [ExportSubgroup("Slope")]
    // Movement & Slope
    [Export] public bool AlignSlope = true;
    
    [ExportSubgroup("Force")]
    // Movement & Force => AddForce
    [Export(PropertyHint.Range, "0.01, 1")] public float ForceFalloffSpeed = 0.1f;
    [Export] public bool ClearForceOnTouchCeiling = true;
    [Export] public bool ClearMotionXOnTouchWall = true;
    public Vector2 CurrentForce;

    [ExportGroup("Gravity")]
    // Gravity
    [Export] public bool EnableGravity = true;
    [Export] public GravityMode GravityModeSetting = GravityMode.Increase;
    [Export] public bool UseDefaultGravity;
    [Export(PropertyHint.Range, "0.01, 50")] public float Gravity = 6.5f;
    [Export] public Vector2 GravityDirection = Vector2.Down;
    public Vector2 GravityMotion;

    [ExportSubgroup("Total Moving Length")] 
    [Export(PropertyHint.Range, "0, 1")] public float DeadZoneX = 0.05f;
    [Export(PropertyHint.Range, "0, 1")] public float DeadZoneY = 0.08f;
    [Export] public bool ClearTotalMovingOnFalling;
    [Export] public bool ClearTotalMovingOnRising;
    [Export] public bool ClearTotalMovingOnJumping = true;
    [Export] public bool ClearTotalMovingOnGrounding = true;
    private Vector2 _positionOfLatestMove;
    private Vector2 _movingLength;
    private Vector2 _totalMovingLength;
    private Vector2 _totalMovingLengthAbs;
    private Vector2 _totalMovingLengthSnap;
    
    [ExportGroup("Jump")]
    // Jump => Jump
    [Export] public bool ClearGravityOnJump = true;
    [Export] public bool ClearGravityOnExitJump = true;
    [Export] public bool CanJumpInAir = true;
    [Export] public int MaxJumpCount = 1;
    [Export] public Vector2 JumpDirection = Vector2.Up;
    [Export(PropertyHint.Range, "0, 1")] public float JumpSlope = 0.35f;
    [Export] public bool JumpHigherOnFastDropping;
    [Export(PropertyHint.Range, "1, 5")] public float JumpHigherOnFastDroppingRatio = 2f;
    public int CurrentJumpCount;
    private bool _isJumping;
    private bool _lastFrameJumping;
    private bool _lastFrameOnFloor;
    
    [ExportGroup("Fast Drop")]
    // FastDrop => FastDrop
    [Export] public bool FastDropOnGrabbing = true;
    [Export] public Vector2 FastDropDirection = Vector2.Down;
    public float FastDropSpeed;
    private bool _isFastDropping;

    [ExportGroup("Grab Wall")]
    // Grab Wall
    [Export] public bool EnableGrabbingWall;
    [Export] public GravityMode GravityModeSettingOnGrabbing = GravityMode.Linear;
    [Export(PropertyHint.Range, "0.01, 20")] public float GravityOnGrabbing = 6f;
    
    [ExportSubgroup("Tic Tac")]
    // TicTac
    [Export] public bool EnableTicTac;
    [Export] public bool TicTacNeedJumpCheck;
    [Export] public bool TicTacAutoFlipInvert;
    [Export] public bool TicTacAutoFlipInvertOnJump;
    [Export(PropertyHint.Range, "0, 1")] public float TicTacSlope = 0.5f;

    #region Delegates

    [Signal]
    public delegate void EnterJumpingEventHandler(CharacterMovementSystem movement);
    
    [Signal]
    public delegate void ExitJumpingEventHandler(CharacterMovementSystem movement);
    
    [Signal]
    public delegate void GroundedEventHandler(CharacterMovementSystem movement);
    
    #endregion
    
    #region Movement

    public void Move(double delta, Vector2 motion, bool slide = true)
    {
        var d = (float)delta;

        // Gravity
        if (EnableGravity)
            motion -= GetGravityMotion();
        
        // Ground Normal
        var n = _rootNode.GetFloorNormal();
        var groundNormal = new Vector2
        {
            X = n.Y,
            Y = -n.X
        };
        groundNormal.Normalized();

        // Update Target Motion
        TargetMotionX = motion.X;
        TargetMotionY = motion.Y;

        // Motion & Slope Align & Force
        var m = Vector2.Zero;

        m += CurrentMotionX * d * Vector2.Right + 
             CurrentMotionY * d * Vector2.Up;

        if (AlignSlope && groundNormal != Vector2.Zero)
            m = DotProduct(m, groundNormal) * groundNormal;

        m += CurrentForce;

        // ClearForceOnTouchCeiling
        if (ClearForceOnTouchCeiling && _rootNode.IsOnCeiling())
        {
            ClearForce();
        }
        
        // ClearMotionXOnTouchWall
        if (ClearMotionXOnTouchWall && _rootNode.IsOnWall())
        {
            var wallNormal = _rootNode.GetWallNormal();
            if (wallNormal.X < 0 && m.X > 0 || wallNormal.X > 0 && m.X < 0)
                m.X = 0;
        }

        // ClearTotalMovingOnRising
        if (ClearTotalMovingOnRising)
            if (IsRising())
                ClearTotalMovingLength();
        
        // ClearTotalMovingOnFalling
        if (ClearTotalMovingOnFalling)
            if (IsFalling())
                ClearTotalMovingLength();

        // Move
        _rootNode.MoveAndCollide(m);
        if (slide)
            _rootNode.MoveAndSlide();
        
        // Update Moving Length
        var moveLength = _rootNode.GlobalPosition - _positionOfLatestMove;
        _movingLength = new Vector2
        {
            X = Math.Abs(moveLength.X) <= DeadZoneX ? 0 : moveLength.X,
            Y = Math.Abs(moveLength.Y) <= DeadZoneY ? 0 : moveLength.Y,
        };
        
        // Total Moving Length
        _totalMovingLength += _movingLength;
        _totalMovingLengthAbs += new Vector2
        {
            X = Math.Abs(_movingLength.X),
            Y = Math.Abs(_movingLength.Y)
        };
        
        _totalMovingLengthSnap += new Vector2
        {
            X = Math.Abs(_movingLength.X),
            Y = Math.Abs(_movingLength.Y)
        };

        if (_movingLength.X > 0 && _totalMovingLengthSnap.X < 0 ||
            _movingLength.X < 0 && _totalMovingLengthSnap.X > 0)
            _totalMovingLengthSnap.X = _movingLength.X;
        if (_movingLength.Y > 0 && _totalMovingLengthSnap.Y < 0 ||
            _movingLength.Y < 0 && _totalMovingLengthSnap.Y > 0)
            _totalMovingLengthSnap.Y = _movingLength.Y;

        // Update Position Of Latest Move
        _positionOfLatestMove = _rootNode.GlobalPosition;
    }

    public bool IsMoving()
    {
        return _movingLength != Vector2.Zero;
    }

    public bool IsMovingHorizontal()
    {
        return _movingLength.X != 0;
    }

    public bool IsMovingVertical()
    {
        return _movingLength.Y != 0;
    }
    
    public bool IsMovingRaw()
    {
        return IsMovingHorizontalRaw() || IsMovingVerticalRaw();
    }

    public bool IsMovingHorizontalRaw()
    {
        return TargetMotionX != 0;
    }

    public bool IsMovingVerticalRaw()
    {
        return TargetMotionY != 0;
    }

    public void ClearMotion()
    {
        TargetMotionX = 0;
        TargetMotionY = 0;
    }

    public void ClearGravity()
    {
        GravityMotion = Vector2.Zero;
    }

    public void ForceClearGravity()
    {
        CurrentMotionY = 0;
    }

    public void ClearAll()
    {
        ClearMotion();
        ClearForce();
        ClearGravity();
        CurrentMotionX = 0;
        CurrentMotionY = 0;
    }

    public void AddForce(Vector2 force)
    {
        CurrentForce += force;
    }

    public void ClearForce()
    {
        CurrentForce = Vector2.Zero;
    }

    private void UpdateFlip(Vector2 motion)
    {
        if (_sprite == null) return;

        if (motion.X != 0 && FlipHAuto)
            _sprite.FlipH = motion.X < 0;
        
        if (motion.Y != 0 && FlipVAuto) 
            _sprite.FlipV = motion.Y < 0;
        
        // TicTac
        var wallNormal = _rootNode.GetWallNormal();
        if (wallNormal != Vector2.Zero && FlipHAuto && IsTicTac())
            _sprite.FlipH = TicTacAutoFlipInvert ? wallNormal.X > 0 : wallNormal.X < 0;
    }

    private void UpdateMovementMotion()
    {
        // Snap
        if ((CurrentMotionX > 0 && TargetMotionX < 0 || CurrentMotionX < 0 && TargetMotionX > 0) && SnapX)
        {
            CurrentMotionX = 0;
        }
        
        if ((CurrentMotionY > 0 && TargetMotionY < 0 || CurrentMotionY < 0 && TargetMotionY > 0) && SnapY)
        {
            CurrentMotionY = 0;
        }

        CurrentMotionX = StrictTo(CurrentMotionX, TargetMotionX, MotionChangeSpeed);
        CurrentMotionY = StrictTo(CurrentMotionY, TargetMotionY, MotionChangeSpeed);
    }

    private void UpdateForce()
    {
        CurrentForce =
            Lerp(CurrentForce, Vector2.Zero, ForceFalloffSpeed);
    }

    #endregion

    #region Gravity

    public Vector2 GetGravityMotion()
    {
        if (_isFastDropping)
        {
            if (FastDropOnGrabbing || ! FastDropOnGrabbing && ! IsGrabbing())
            {
                if (! _rootNode.IsOnFloor()) 
                    GravityMotion += FastDropDirection * FastDropSpeed;
            }
            _isFastDropping = false;
        }
        return GravityMotion;
    }

    public bool IsRising()
    {
        return _movingLength.Y < 0;
    }

    public bool IsFalling()
    {
        return _movingLength.Y > 0;
    }

    public Vector2 GetMovingLength()
    {
        return _movingLength;
    }

    public Vector2 GetTotalMovingLength(TotalMovingLengthType type)
    {
        switch (type)
        {
            case TotalMovingLengthType.Snap:
                return _totalMovingLengthSnap;
            case TotalMovingLengthType.Abs:
                return _totalMovingLengthAbs;
            case TotalMovingLengthType.Default:
                return _totalMovingLength;
        }
        
        return Vector2.Zero;
    }

    public void ClearTotalMovingLength()
    {
        _totalMovingLength = Vector2.Zero;
        _totalMovingLengthAbs = Vector2.Zero;
        _totalMovingLengthSnap = Vector2.Zero;
    }

    private void UpdateGravityMotion()
    {
        if (! EnableGravity) return;

        var grabbing = IsGrabbing();
        var gravity = UseDefaultGravity ?
            ProjectSettings.GetSetting("physics/2d/default_gravity").AsSingle() * 0.01f
            : grabbing ? GravityOnGrabbing : Gravity;
        var setting = grabbing ? GravityModeSettingOnGrabbing : GravityModeSetting;
        
        if (! _rootNode.IsOnFloor())
        {
            switch (setting)
            {
                case GravityMode.None:
                    GravityMotion = Vector2.Zero;
                    break;
                case GravityMode.Linear:
                    GravityMotion = GravityDirection * gravity * 2;
                    break;
                case GravityMode.Increase:
                    GravityMotion += GravityDirection * gravity;
                    break;
            }
        }
        else
        {
            ClearGravity();
        }
    }

    #endregion

    #region Jump

    public void Jump(float force, float ticTacForce = -1)
    {
        if (ticTacForce < 0)
            ticTacForce = force;
        
        var airCheck = CanJumpInAir || ! CanJumpInAir && _rootNode.IsOnFloor();
        var countCheck = CurrentJumpCount < MaxJumpCount;
        var jumpCheck = airCheck && countCheck;
        if (jumpCheck || ! TicTacNeedJumpCheck && IsTicTac())
        {
            DoJump(force, ticTacForce);
        }
    }

    public void ExitJump()
    {
        _isJumping = false;
        CurrentJumpCount = 0;
    }

    public void UpdateJump()
    {
        if (!_lastFrameJumping && _isJumping)
        {
            // TODO :: 跳起
        }
        
        if (_lastFrameOnFloor && !_rootNode.IsOnFloor())
        {
            // TODO :: 离地
        }
        
        if (_rootNode.IsOnFloor())
        {
            if (_isJumping)
            {
                // TODO :: 跳跃落地
                ExitJump();
                EmitSignal("ExitJumping", this);
            }

            if (!_lastFrameOnFloor)
            {
                // TODO :: 着地
                if (ClearGravityOnExitJump)
                    ForceClearGravity();
            
                EmitSignal("Grounded", this);
                
                if (ClearTotalMovingOnGrounding)
                    ClearTotalMovingLength();
            }
        }

        _lastFrameJumping = _isJumping;
        _lastFrameOnFloor = _rootNode.IsOnFloor();
    }

    public bool IsJumping()
    {
        return _isJumping;
    }

    private void DoJump(float force, float ticTacForce)
    {
        if (ClearGravityOnJump)
            ClearGravity();

        var ticTac = IsTicTac();
        var f = ticTac ? ticTacForce : force;
        
        // TicTac Auto Flip
        var wallNormal = _rootNode.GetWallNormal();
        if (ticTac && wallNormal.X != 0 && FlipHAuto)
        {
            _sprite.FlipH = TicTacAutoFlipInvertOnJump ? wallNormal.X < 0 : wallNormal.X > 0;
        }

        if (JumpHigherOnFastDropping && _isFastDropping && _rootNode.IsOnFloor())
            f *= JumpHigherOnFastDroppingRatio;

        AddForce(f * GetJumpDirection());

        if (! IsGrabbing()) 
            CurrentJumpCount ++;
        _isJumping = true;
        
        // Signal
        EmitSignal("EnterJumping", this);
        
        if (ClearTotalMovingOnJumping)
            ClearTotalMovingLength();
    }

    private Vector2 GetJumpDirection()
    {
        if (IsGrabbing() && EnableTicTac)
        {
            var wallNormal = _rootNode.GetWallNormal();

            return wallNormal * TicTacSlope + JumpDirection * (1 - TicTacSlope);
        }

        var moveDirection = TargetMotionX == 0 ? JumpDirection : (
            TargetMotionX > 0 ? Vector2.Right : Vector2.Left
            );
        
        return moveDirection * JumpSlope + JumpDirection * (1 - JumpSlope);
    }

    #endregion

    #region Fast Drop

    public void FastDrop(float speed, Vector2 direction)
    {
        _isFastDropping = true;
        FastDropSpeed = speed;
        FastDropDirection = direction;
    }
    
    public void FastDrop(float speed = 1000)
    {
        _isFastDropping = true;
        FastDropSpeed = speed;
    }

    public bool IsFastDropping()
    {
        return _isFastDropping;
    }

    #endregion
    
    #region Grabbing & TicTac

    public bool IsGrabbing()
    {
        return EnableGrabbingWall && _rootNode.IsOnWallOnly();
    }

    public bool IsTicTac()
    {
        return IsGrabbing() && EnableTicTac;
    }

    #endregion
    
    private void AutoBindRootNode()
    {
        var parent = GetParent<CharacterBody2D>();
        if (parent != null)
        {
            _rootNode = parent;
            // TODO :: MyTools 
            GD.Print("Found \"CharacterBody2D\" !");
        }
    }

    public override void _Ready()
    {
        if (_rootNode == null)
        {
            AutoBindRootNode();
        }
    }

    public override void _Process(double delta)
    {
        UpdateJump();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_rootNode == null) return;

        UpdateGravityMotion();

        UpdateMovementMotion();
        
        UpdateForce();

        UpdateFlip(new Vector2
        {
            X = CurrentMotionX,
            Y = CurrentMotionY
        });
    }

    #region Enum

    public enum TotalMovingLengthType
    {
        Snap, Abs, Default
    }

    public enum GravityMode
    {
        None,
        Linear,
        Increase
    }

    #endregion
    
    #region 移植

    public static float StrictTo(float a, float b, float j)
    {
        if (a > b) return InRange(a - j, b, a);
        if (a < b) return InRange(a + j, a, b);
        return a;
    }
        
    public static int StrictTo(int a, int b, int j)
    {
        if (a > b) return InRange(a - j, b, a);
        if (a < b) return InRange(a + j, a, b);
        return a;
    }
    
    public static int InRange(int n, int min, int max)
    {
        if (n < min) return min;
        if (n > max) return max;
        return n;
    }
        
    public static float InRange(float n, float min, float max)
    {
        if (n < min) return min;
        if (n > max) return max;
        return n;
    }

    #endregion

    #region 新

    public static float DotProduct(Vector2 vector1, Vector2 vector2)
    {
        return vector1.X * vector2.X + vector1.Y * vector2.Y;
    }

    public static Vector2 Lerp(Vector2 a, Vector2 b, float t)
    {
        return new Vector2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
    }
    
    #endregion
}