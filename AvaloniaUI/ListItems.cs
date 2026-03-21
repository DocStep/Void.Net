using System;
using System.Collections.Generic;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Avalonia.LogicalTree;
using Avalonia.Input;

namespace AvaloniaUI;


internal class ListItems : ListBox {

    protected override void OnPointerPressed (PointerPressedEventArgs e) {
        //base.OnPointerPressed(e);
        e.Handled = true;
    }
}
