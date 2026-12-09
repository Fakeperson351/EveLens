// EveLens — Character Intelligence for EVE Online
// Copyright © 2006-2021 EVEMon Development Team, © 2025-2026 Alia Collins
// Built with Claude Code (Anthropic)
// Licensed under GPL v2 — see LICENSE for details

using System;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using EveLens.Common.Services;

namespace EveLens.Avalonia.Views.Dialogs
{
    /// <summary>
    /// Lets the user record when a character's Omega time runs out. ESI does not expose
    /// subscription state, so this date is entered by hand and then just counts down.
    /// </summary>
    public partial class OmegaExpiryWindow : Window
    {
        /// <summary>Initializes a new instance of the dialog.</summary>
        public OmegaExpiryWindow()
        {
            InitializeComponent();

            HeaderText.Text = Loc.Get("Omega.SetTitle");
            HintText.Text = Loc.Get("Omega.SetHint");
            OkButton.Content = Loc.Get("Action.Save");
            CancelButton.Content = Loc.Get("Action.Cancel");
            Plus30Button.Content = "+30";
            Plus90Button.Content = "+90";
            ClearButton.Content = Loc.Get("Omega.Clear");
        }

        /// <summary>Gets the entered expiry, or null when the user cleared it.</summary>
        public DateTime? SelectedExpiry { get; private set; }

        /// <summary>Gets whether the dialog produced a value (accepted rather than cancelled).</summary>
        public bool Accepted { get; private set; }

        /// <summary>
        /// Prepares the dialog for one character.
        /// </summary>
        /// <param name="characterName">The character name, for the header line.</param>
        /// <param name="current">The currently stored expiry, if any.</param>
        public void Configure(string characterName, DateTime? current)
        {
            Title = characterName;
            DateBox.Text = current?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                           ?? string.Empty;
            DateBox.Watermark = "yyyy-MM-dd";
        }

        private void Shift(int days)
        {
            DateTime basis = OmegaTracker.ParseDate(DateBox.Text) ?? DateTime.UtcNow.Date;
            DateBox.Text = basis.AddDays(days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        private void OnPlus30Click(object? sender, RoutedEventArgs e) => Shift(30);

        private void OnPlus90Click(object? sender, RoutedEventArgs e) => Shift(90);

        private void OnClearClick(object? sender, RoutedEventArgs e)
        {
            DateBox.Text = string.Empty;
            SelectedExpiry = null;
            Accepted = true;
            Close();
        }

        private void OnOkClick(object? sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(DateBox.Text))
            {
                SelectedExpiry = null;
                Accepted = true;
                Close();
                return;
            }

            DateTime? parsed = OmegaTracker.ParseDate(DateBox.Text);
            if (parsed is null)
                return; // keep the dialog open on an unparsable date

            SelectedExpiry = parsed;
            Accepted = true;
            Close();
        }

        private void OnCancelClick(object? sender, RoutedEventArgs e) => Close();
    }
}
