using Renga.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Renga.Presentation
{
    internal static class RengaInput
    {
        public static void Poll(RengaController controller)
        {
            var keyboard = Keyboard.current;
            if (!Application.isFocused || keyboard == null)
                return;

            if (controller.IsConfirmingRestart)
            {
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                    controller.ConfirmRestart();
                else if (keyboard.escapeKey.wasPressedThisFrame)
                    controller.CancelRestart();
                return;
            }

            if (controller.IsSelectingTail)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                    controller.CancelDeposit();
                else if (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame ||
                         keyboard.numpadEnterKey.wasPressedThisFrame)
                    controller.TryDeposit();
                else if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
                    controller.AdjustTail(-1);
                else if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
                    controller.AdjustTail(1);
                return;
            }

            if (keyboard.rKey.wasPressedThisFrame)
                controller.OpenRestartConfirmation();
            else if (keyboard.spaceKey.wasPressedThisFrame)
                controller.TryDeposit();
            else if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame)
                controller.TryMove(Direction.North);
            else if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
                controller.TryMove(Direction.East);
            else if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame)
                controller.TryMove(Direction.South);
            else if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
                controller.TryMove(Direction.West);
        }
    }
}
