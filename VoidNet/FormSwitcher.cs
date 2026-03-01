using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;

internal sealed class FormSwitcher : ApplicationContext {

    private Form _current;

    internal void Switch (Form newForm) {
        if (_current != null) {
            _current.FormClosed -= OnFormClosed;
            _current.Hide();
        }

        _current = newForm;
        MainForm = newForm;

        _current.FormClosed += OnFormClosed;
        _current.Show();
    }

    private void OnFormClosed (object sender, FormClosedEventArgs e) {

        /// Only exit if this form is still the active main form
        if (sender == _current)
            ExitThread();
    }

}
