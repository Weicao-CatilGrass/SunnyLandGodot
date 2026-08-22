using Godot;
using System;
using SunnyLand.scripts;

public partial class Movement : CharacterBody2D
{
    [Export] private CharacterMovementSystem _system;
    [Export] private AnimatedSprite2D _animatedSprite;
	
    [Export] private float _jumpForce;
	
    [Export] private float _speed;
    [Export] private float _runningSpeed;

    private float _currentSpeed;
    private float _targetSpeed;
    
    private bool _jumpTrigger;

    private bool _dashTrigger;
    private bool _canDash = true;

    private bool _cheat;


    public override void _Process(double delta)
    {
        if (IsJumpPressed())
            _jumpTrigger = true;
        
        if (IsDashPressed())
            _dashTrigger = true;

        if (IsCheatPressed())
        {
            _cheat = !_cheat;
            _system.ClearAll();
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        // 按键方向
        Vector2 vector = GetVector();
        
        // 作弊
        _system.EnableGravity = ! _cheat;
        _system.AlignSlope = !_cheat;

        // 是否跑步
        if (IsRunPress() && _system.IsMovingHorizontal())
        {
            _targetSpeed = _runningSpeed;
        }
        else
        {
            _targetSpeed = _speed;
        }

        _currentSpeed = Mathf.Lerp(_currentSpeed, _targetSpeed, 0.4f);

        // 跳跃
        if (_jumpTrigger)
        {
            _jumpTrigger = false;
            _system.Jump(_jumpForce, _jumpForce * 2);
        }
        
        // 冲刺
        if (_dashTrigger)
        {
            _dashTrigger = false;

            if (_canDash)
            {
                _system.ForceClearGravity();
                _system.AddForce(_jumpForce * vector);
                _canDash = false;
            }
        }
        
        // 最终移动
        var motion = vector.X * Vector2.Right * _currentSpeed;
        
        // 作弊开启时添加上方向移动
        if (_cheat)
            motion += vector.Y * Vector2.Up * _currentSpeed;

        _system.Move(delta, motion);

        if (vector.Y > 0)
            _system.FastDrop(_speed * 10);
        
        // 动画处理
        UpdateAnimation();
    }

    private void UpdateAnimation()
    {
        if (_system.IsGrabbing())
        {
            _animatedSprite.Play("idle");
        }
        else
        if (_system.IsJumping() && _system.IsRising())
        {
            _animatedSprite.Play("jump");
        }
        else
        if (!IsOnFloor() && _system.IsFalling())
        {
            _animatedSprite.Play("falling");
        }
        else
        if (_system.IsMovingHorizontalRaw())
        {
            _animatedSprite.Play("run");
        }
        else
        {
            _animatedSprite.Play("idle");
        }
    }

    public void RestoreDash(CharacterMovementSystem system)
    {
        _canDash = true;
    }

    private Vector2 GetVector()
    {
        return Input.GetVector("input_left", "input_right", "input_up", "input_down");
    }

    private bool IsJumpPressed()
    {
        return Input.IsActionJustPressed("jump");
    }
    
    private bool IsDashPressed()
    {
        return Input.IsActionJustPressed("dash");
    }
    
    private bool IsCheatPressed()
    {
        return Input.IsActionJustPressed("cheat_button");
    }
    
    private bool IsRunPress()
    {
        return Input.IsActionPressed("run");
    }
}