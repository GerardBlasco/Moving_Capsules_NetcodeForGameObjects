using UnityEngine;

public static class GameState
{
    private static bool inputsAllowed = true;

    public static void EnableInputs()
    {
        inputsAllowed = true;
    }

    public static void DisableInputs()
    {
        inputsAllowed = false;
    }

    public static bool InputsAllowed()
    {
        return inputsAllowed;
    }
}
