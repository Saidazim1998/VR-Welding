using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

public struct STM32DeviceState : IInputStateTypeInfo
{
    // Input System bu structni identifikatsiya qilish uchun
    // 4 ta belgidan iborat "format" talab qiladi
    public FourCC format => new FourCC('S', 'T', 'M', '2');

    // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
    // BASHNYA signallari (PLATA21)
    // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━

    // layout = bu control qanday tur (Axis, Button, Vector2...)
    // offset = xotirada qaysi baytdan boshlanadi
    [InputControl(name = "verAnalog", layout = "Axis", offset = 0)]
    public float ver_analog;        // 4 bayt (float)

    [InputControl(name = "horAnalog", layout = "Axis", offset = 4)]
    public float hor_analog;        // 4 bayt → offset 4 dan boshlanadi

    [InputControl(name = "pultPushka", layout = "Button", offset = 8, bit = 0)]
    public byte pult_buttons;       // 1 bayt ichida bir nechta button

    [InputControl(name = "pultPkt", layout = "Button", offset = 8, bit = 1)]
    // yuqoridagi XUDDI SHU bayt, lekin boshqa bit

    // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
    // TABLO signallari (PLATA12)
    // ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━

    [InputControl(name = "lamOngPav",  layout = "Button", offset = 9, bit = 0)]
    [InputControl(name = "lamChapPav", layout = "Button", offset = 9, bit = 1)]
    [InputControl(name = "kalFar",     layout = "Button", offset = 9, bit = 2)]
    [InputControl(name = "kalStart",   layout = "Button", offset = 9, bit = 3)]
    [InputControl(name = "lamGab",     layout = "Button", offset = 9, bit = 4)]
    [InputControl(name = "qolT1",      layout = "Button", offset = 9, bit = 5)]
    public byte tablo_buttons;      // 6 ta button → 1 baytga sig'adi

    [InputControl(name = "skor1",    layout = "Axis", offset = 10)]
    public float skor_1;            // offset 10 = 8(float) + 1(byte) + 1(byte)

    [InputControl(name = "skor2",    layout = "Axis", offset = 14)]
    public float skor_2;

    [InputControl(name = "skor3",    layout = "Axis", offset = 18)]
    public float skor_3;

    [InputControl(name = "skor4",    layout = "Axis", offset = 22)]
    public float skor_4;

    [InputControl(name = "skor5",    layout = "Axis", offset = 26)]
    public float skor_5;

    [InputControl(name = "orqaSkor", layout = "Axis", offset = 30)]
    public float orqa_skor;

    [InputControl(name = "gaz",      layout = "Axis", offset = 34)]
    public float gaz;

    [InputControl(name = "rul",      layout = "Axis", offset = 38)]
    public float rul;

    [InputControl(name = "mufta",    layout = "Axis", offset = 42)]
    public float mufta;

    [InputControl(name = "tormoz",   layout = "Axis", offset = 46)]
    public float tormoz;
}