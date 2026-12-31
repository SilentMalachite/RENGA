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

            bool enter = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
            if (controller.IsChoosingMode)
            {
                if (keyboard.escapeKey.wasPressedThisFrame || keyboard.mKey.wasPressedThisFrame)
                    controller.CloseModes(false);
                else if (enter)
                    controller.CloseModes(true);
                else if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame)
                    controller.BrowseModes(-1);
                else if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame)
                    controller.BrowseModes(1);
                return;
            }

            if (controller.IsConfirmingRestart)
            {
                if (enter)
                    controller.ConfirmRestart();
                else if (keyboard.escapeKey.wasPressedThisFrame)
                    controller.CancelRestart();
                return;
            }

            if (controller.IsSelectingTail)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                    controller.CancelDeposit();
                else if (keyboard.spaceKey.wasPressedThisFrame || enter)
                    controller.TryDeposit();
                else if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
                    controller.AdjustTail(-1);
                else if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
                    controller.AdjustTail(1);
                return;
            }

            if (keyboard.mKey.wasPressedThisFrame)
                controller.OpenModes();
            else if (enter && controller.Snapshot.Status == GameStatus.StageCleared)
                controller.AdvanceStage();
            else if (keyboard.rKey.wasPressedThisFrame)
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
