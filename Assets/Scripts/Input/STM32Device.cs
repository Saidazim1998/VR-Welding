using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Layouts;

// Bu attribute Input System ga layout'ni bildiradi
[InputControlLayout(
    stateType = typeof(STM32DeviceState),
    displayName = "STM32 Tank Controller"
)]
public class STM32Device : InputDevice
{
    // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
    // Public properties — koddan ishlatish uchun
    // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━

    // BASHNYA
    public AxisControl   verAnalog   { get; private set; }
    public AxisControl   horAnalog   { get; private set; }
    public ButtonControl pultPushka  { get; private set; }
    public ButtonControl pultPkt     { get; private set; }

    // TABLO — buttonlar
    public ButtonControl lamOngPav   { get; private set; }
    public ButtonControl lamChapPav  { get; private set; }
    public ButtonControl kalFar      { get; private set; }
    public ButtonControl kalStart    { get; private set; }
    public ButtonControl lamGab      { get; private set; }
    public ButtonControl qolT1       { get; private set; }

    // TABLO — analog
    public AxisControl   skor1       { get; private set; }
    public AxisControl   skor2       { get; private set; }
    public AxisControl   skor3       { get; private set; }
    public AxisControl   skor4       { get; private set; }
    public AxisControl   skor5       { get; private set; }
    public AxisControl   orqaSkor    { get; private set; }
    public AxisControl   gaz         { get; private set; }
    public AxisControl   rul         { get; private set; }
    public AxisControl   mufta       { get; private set; }
    public AxisControl   tormoz      { get; private set; }

    // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
    // FinishSetup — controllarni ulash
    // Input System device yaratganda bir marta chaqiradi
    // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
    protected override void FinishSetup()
    {
        base.FinishSetup();

        // Struct dagi [InputControl(name = "...")] bilan mos kelishi kerak!
        verAnalog   = GetChildControl<AxisControl>("verAnalog");
        horAnalog   = GetChildControl<AxisControl>("horAnalog");
        pultPushka  = GetChildControl<ButtonControl>("pultPushka");
        pultPkt     = GetChildControl<ButtonControl>("pultPkt");

        lamOngPav   = GetChildControl<ButtonControl>("lamOngPav");
        lamChapPav  = GetChildControl<ButtonControl>("lamChapPav");
        kalFar      = GetChildControl<ButtonControl>("kalFar");
        kalStart    = GetChildControl<ButtonControl>("kalStart");
        lamGab      = GetChildControl<ButtonControl>("lamGab");
        qolT1       = GetChildControl<ButtonControl>("qolT1");

        skor1       = GetChildControl<AxisControl>("skor1");
        skor2       = GetChildControl<AxisControl>("skor2");
        skor3       = GetChildControl<AxisControl>("skor3");
        skor4       = GetChildControl<AxisControl>("skor4");
        skor5       = GetChildControl<AxisControl>("skor5");
        orqaSkor    = GetChildControl<AxisControl>("orqaSkor");
        gaz         = GetChildControl<AxisControl>("gaz");
        rul         = GetChildControl<AxisControl>("rul");
        mufta       = GetChildControl<AxisControl>("mufta");
        tormoz      = GetChildControl<AxisControl>("tormoz");
    }

    // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
    // current — global access uchun
    // xuddi Keyboard.current, Mouse.current kabi
    // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
    public static STM32Device current { get; private set; }

    public override void MakeCurrent()
    {
        base.MakeCurrent();
        current = this;
    }

    protected override void OnRemoved()
    {
        base.OnRemoved();
        if (current == this)
            current = null;
    }
}