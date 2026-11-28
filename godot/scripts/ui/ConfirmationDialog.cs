using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TransportSandbox;

public enum DialogResult { None, OK, Cancel, Abort, Retry, Ignore, Yes, No }
public enum MessageBoxButtons { OK, OKCancel, AbortRetryIgnore, YesNoCancel, YesNo, RetryCancel }
public enum MessageBoxIcon { None=0, Error=16, Question=32, Warning=48, Information=64 }
public enum MessageBoxDefaultButton { Button1=0, Button2=256, Button3=512 }

/// <summary>Game-styled modal with Windows Forms button/result conventions and a nonblocking C# API.</summary>
public partial class ConfirmationDialog : GameWindow
{
    private readonly TaskCompletionSource<DialogResult> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public readonly Dictionary<DialogResult, GameButton> Choices = new();
    private string _text = "";
    private MessageBoxButtons _buttons;
    private MessageBoxIcon _icon;
    private MessageBoxDefaultButton _defaultButton;
    private bool _finished;
    private DialogResult DismissResult => Choices.ContainsKey(DialogResult.Cancel) ? DialogResult.Cancel
        : Choices.ContainsKey(DialogResult.No) ? DialogResult.No : Choices.Count==1 ? DialogResult.OK : DialogResult.Cancel;

    public static Task<DialogResult> ShowAsync(WindowManager owner, string text, string caption="Confirmation",
        MessageBoxButtons buttons=MessageBoxButtons.OK, MessageBoxIcon icon=MessageBoxIcon.None,
        MessageBoxDefaultButton defaultButton=MessageBoxDefaultButton.Button1)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if(!Enum.IsDefined(buttons)||!Enum.IsDefined(icon)||!Enum.IsDefined(defaultButton))throw new ArgumentOutOfRangeException(nameof(buttons));
        var dialog = new ConfirmationDialog { WindowTitle=caption, _text=text, _buttons=buttons, _icon=icon, _defaultButton=defaultButton,
            Modal=true, Collapsible=false, Minimizable=false, ScrollBody=false, Bounds=new(0,0,440,210), MinimumSize=new(320,180) };
        owner.AddWindow(dialog);
        dialog.Place(WindowPlacement.Center);
        dialog.Open();
        var choices=new List<GameButton>(dialog.Choices.Values);
        var focus=choices[Math.Min((int)defaultButton/256,choices.Count-1)];
        Callable.From(()=> { if(IsInstanceValid(focus)&&focus.IsInsideTree())focus.GrabFocus(); }).CallDeferred();
        return dialog._completion.Task;
    }
    public override void _Ready()
    {
        base._Ready();
        var content=new HBoxContainer { SizeFlagsVertical=SizeFlags.ExpandFill };
        Body.AddChild(content);
        if(_icon!=MessageBoxIcon.None)
        {
            string symbol=_icon switch { MessageBoxIcon.Question=>"?",MessageBoxIcon.Information=>"i",MessageBoxIcon.Error=>"×",_=>"!" };
            UiSkin.Label(content,symbol,28,_icon==MessageBoxIcon.Error?"e59078":"e6cf8a");
        }
        var message=UiSkin.Label(content,_text,13);
        message.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        message.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        var row=new HBoxContainer { Alignment=BoxContainer.AlignmentMode.End };
        Footer.AddChild(row);
        DialogResult[] choices=_buttons switch
        {
            MessageBoxButtons.OKCancel=>new[]{DialogResult.OK,DialogResult.Cancel},
            MessageBoxButtons.YesNo=>new[]{DialogResult.Yes,DialogResult.No},
            MessageBoxButtons.YesNoCancel=>new[]{DialogResult.Yes,DialogResult.No,DialogResult.Cancel},
            MessageBoxButtons.RetryCancel=>new[]{DialogResult.Retry,DialogResult.Cancel},
            MessageBoxButtons.AbortRetryIgnore=>new[]{DialogResult.Abort,DialogResult.Retry,DialogResult.Ignore},
            _=>new[]{DialogResult.OK}
        };
        foreach(var result in choices)
        {
            var button=new GameButton();button.SetContent(result.ToString());button.CustomMinimumSize=new(82,34);
            row.AddChild(button);Choices.Add(result,button);button.Pressed+=()=>Complete(result);
        }
        Closed+=()=>Complete(DismissResult);
    }
    private void Complete(DialogResult result)
    {
        if(_finished)return;
        _finished=true;
        Manager.Unregister(this);
        _completion.TrySetResult(result);
    }
    public override void _ExitTree()
    {
        // Scene changes and quitting must not leave callers awaiting a dead dialog.
        if(!_finished){_finished=true;_completion.TrySetResult(DialogResult.Cancel);}
    }
}
