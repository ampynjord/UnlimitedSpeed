using System;
using System.Globalization;
using System.Text;
using Sandbox.Graphics.GUI;
using VRageMath;

namespace UnlimitedSpeed
{
    /// <summary>Fenêtre de réglage ouverte depuis le bouton de configuration de Pulsar.</summary>
    class ConfigScreen : MyGuiScreenBase
    {
        const float Width = 0.6f;
        const float Height = 0.46f;
        const float Left = -Width / 2f + 0.03f;
        const float RowHeight = 0.05f;

        readonly SpeedConfig config = SpeedConfig.Current;

        MyGuiControlButton modeButton;
        MyGuiControlTextbox globalBox, smallBox, largeBox, playerBox;
        MyGuiControlCheckbox smallCheck, largeCheck, playerCheck;

        public ConfigScreen()
            : base(new Vector2(0.5f, 0.5f), MyGuiConstants.SCREEN_BACKGROUND_COLOR, new Vector2(Width, Height), isTopMostScreen: false)
        {
            EnabledBackgroundFade = true;
            m_closeOnEsc = true;
            CloseButtonEnabled = true;
            RecreateControls(true);
        }

        public override string GetFriendlyName() => "UnlimitedSpeedConfig";

        public override void RecreateControls(bool constructor)
        {
            base.RecreateControls(constructor);
            AddCaption("Unlimited Speed");

            float y = -Height / 2f + 0.1f;

            AddLabel(y, "Mode");
            modeButton = new MyGuiControlButton(
                new Vector2(0.06f, y), size: new Vector2(0.2f, 0.04f), text: new StringBuilder(ModeText(config.Mode)),
                onButtonClick: _ => CycleMode());
            Controls.Add(modeButton);
            y += RowHeight * 1.4f;

            AddLabel(y, "Global speed (m/s)");
            globalBox = AddBox(y, config.GlobalSpeed);
            y += RowHeight * 1.4f;

            AddLabel(y, "Small grid (m/s)");
            smallBox = AddBox(y, config.SmallGridSpeed);
            smallCheck = AddCheck(y, config.SmallGridUnlimited);
            y += RowHeight;

            AddLabel(y, "Large grid (m/s)");
            largeBox = AddBox(y, config.LargeGridSpeed);
            largeCheck = AddCheck(y, config.LargeGridUnlimited);
            y += RowHeight;

            AddLabel(y, "Player jetpack, total (m/s)");
            playerBox = AddBox(y, config.PlayerSpeed);
            playerCheck = AddCheck(y, config.PlayerUnlimited);
            Controls.Add(new MyGuiControlLabel(new Vector2(Left + 0.02f, y + 0.026f), textScale: 0.6f,
                text: "Never below the fastest grid limit"));

            Controls.Add(new MyGuiControlButton(
                new Vector2(0f, Height / 2f - 0.05f), size: new Vector2(0.2f, 0.04f), text: new StringBuilder("Apply"),
                onButtonClick: _ => Apply()));

            UpdateEnabledStates();
        }

        /// <summary>Grise les champs sans effet dans le mode courant.</summary>
        void UpdateEnabledStates()
        {
            bool perCategory = config.Mode == SpeedMode.PerCategory;

            globalBox.Enabled = config.Mode == SpeedMode.Global;

            smallCheck.Enabled = largeCheck.Enabled = playerCheck.Enabled = perCategory;
            smallBox.Enabled = perCategory && !smallCheck.IsChecked;
            largeBox.Enabled = perCategory && !largeCheck.IsChecked;
            playerBox.Enabled = perCategory && !playerCheck.IsChecked;
        }

        void AddLabel(float y, string text) =>
            Controls.Add(new MyGuiControlLabel(new Vector2(Left, y), text: text));

        MyGuiControlTextbox AddBox(float y, float value)
        {
            var box = new MyGuiControlTextbox(new Vector2(0.06f, y), value.ToString("0.##", CultureInfo.InvariantCulture), 12)
            {
                Size = new Vector2(0.14f, 0.04f),
            };
            Controls.Add(box);
            return box;
        }

        MyGuiControlCheckbox AddCheck(float y, bool isChecked)
        {
            var check = new MyGuiControlCheckbox(new Vector2(0.185f, y), isChecked: isChecked);
            check.IsCheckedChanged = _ => UpdateEnabledStates();
            Controls.Add(check);
            Controls.Add(new MyGuiControlLabel(new Vector2(0.21f, y), text: "Unlimited", textScale: 0.7f));
            return check;
        }

        void CycleMode()
        {
            config.Mode = (SpeedMode)(((int)config.Mode + 1) % 4);
            modeButton.Text = ModeText(config.Mode);
            UpdateEnabledStates();
        }

        static string ModeText(SpeedMode mode)
        {
            switch (mode)
            {
                case SpeedMode.Unlimited: return "Unlimited";
                case SpeedMode.Global: return "Global";
                case SpeedMode.PerCategory: return "Per category";
                default: return "Game default";
            }
        }

        static float Parse(MyGuiControlTextbox box, float fallback)
        {
            string text = box.Text.Trim().Replace(',', '.');
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && value >= 0f
                ? value
                : fallback;
        }

        void Apply()
        {
            config.GlobalSpeed = Parse(globalBox, config.GlobalSpeed);
            config.SmallGridSpeed = Parse(smallBox, config.SmallGridSpeed);
            config.LargeGridSpeed = Parse(largeBox, config.LargeGridSpeed);
            config.PlayerSpeed = Parse(playerBox, config.PlayerSpeed);
            config.SmallGridUnlimited = smallCheck.IsChecked;
            config.LargeGridUnlimited = largeCheck.IsChecked;
            config.PlayerUnlimited = playerCheck.IsChecked;

            // Un jetpack plus lent que le grid le plus rapide ne peut pas suivre un vaisseau à pleine vitesse.
            if (config.Mode == SpeedMode.PerCategory && !config.PlayerUnlimited)
                config.PlayerSpeed = Math.Max(config.PlayerSpeed, config.FastestGridLimit());

            SpeedConfig.Save();
            Plugin.RefreshLoadedGrids();
            CloseScreen();
        }
    }
}
