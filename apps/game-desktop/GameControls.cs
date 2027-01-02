using Godot;

// Use logical letters for shortcuts (M on AZERTY is not the physical US M).
// Match the event that reached the current context, never poll a held action for a dialogue.
internal static class GameControls
{
    static readonly StringName Up="walk_up",Down="walk_down",Left="walk_left",Right="walk_right";
    internal static readonly StringName Use="explore_interact",Next="dialogue_next",Book="explore_notebook",
        Map="explore_map",Arts="explore_arts",Save="explore_save",Cancel="game_back",Cycle="explore_cycle";
    // Run before the first physical or injected key event reaches Godot.
    internal static void Initialize()=>PlayerPreferences.Current.ApplyVolume();
    internal static void ApplyShortcuts(PlayerPreferences settings)
    {
        void Replace(StringName action,Key key)
        {
            InputMap.ActionEraseEvents(action);
            InputMap.ActionAddEvent(action,new InputEventKey{Keycode=key});
        }
        Replace(Book,settings.Book);Replace(Map,settings.Map);Replace(Arts,settings.Arts);
    }
    static GameControls()
    {
        Bind(Up,Key.Up,Key.Z,Key.W);Bind(Down,Key.Down,Key.S);
        Bind(Left,Key.Left,Key.Q,Key.A);Bind(Right,Key.Right,Key.D);
        Bind(Use,Key.E);Bind(Next,Key.E,Key.Enter,Key.KpEnter,Key.Space);
        Bind(Book,PlayerPreferences.Current.Book);Bind(Map,PlayerPreferences.Current.Map);Bind(Arts,PlayerPreferences.Current.Arts);Bind(Save,Key.F5);
        Bind(Cancel,Key.Escape);Bind(Cycle,Key.Tab);
    }
    static void Bind(StringName action,params Key[] keys)
    {
        if(InputMap.HasAction(action))return;
        InputMap.AddAction(action);
        foreach(var key in keys)InputMap.ActionAddEvent(action,new InputEventKey{Keycode=key});
    }
    internal static bool SprintHeld()=>Input.IsKeyPressed(Key.Shift)||Input.IsPhysicalKeyPressed(Key.Shift);
    internal static Vector2 Direction()=>new(Input.GetAxis(Left,Right),Input.GetAxis(Up,Down));
    // J is the default, but an existing custom key assignment keeps priority.
    internal static Key QuestKey=>new[]{Key.J,Key.K,Key.L,Key.H}.First(k=>k!=PlayerPreferences.Current.Book&&k!=PlayerPreferences.Current.Map&&k!=PlayerPreferences.Current.Arts);
    internal static Key FavoriteKey=>new[]{Key.F,Key.V,Key.B,Key.N}.First(k=>k!=PlayerPreferences.Current.Book&&k!=PlayerPreferences.Current.Map&&k!=PlayerPreferences.Current.Arts);
    internal static bool Interact(InputEvent e)=>e.IsActionPressed(Use);
    internal static bool Advance(InputEvent e)=>e.IsActionPressed(Next);
    internal static string Label(StringName action)=>InputMap.ActionGetEvents(action)
        .OfType<InputEventKey>().First().Keycode.ToString();
}
