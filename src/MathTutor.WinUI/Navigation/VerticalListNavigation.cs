using System;
using MathTutor.WinUI.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace MathTutor.WinUI.Navigation;

internal static class VerticalListNavigation
{
    public static void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (sender is not ListView list ||
            e.Key is not (VirtualKey.Up or VirtualKey.Down))
            return;

        if (list.Items.Count == 0)
            return;

        e.Handled = true;
        int index = Math.Clamp(
            list.SelectedIndex + (e.Key == VirtualKey.Down ? 1 : -1),
            0, list.Items.Count - 1);
        list.SelectedIndex = index;
        list.ScrollIntoView(list.SelectedItem);

        if (list.ContainerFromIndex(index) is ListViewItem item)
        {
            item.Focus(FocusState.Keyboard);
            return;
        }

        // Si el contenedor aún estaba virtualizado tras ScrollIntoView, reintentar
        // cuando el dispatcher complete la materialización visual.
        list.DispatcherQueue?.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (list.SelectedIndex != index)
                return;

            if (list.ContainerFromIndex(index) is ListViewItem deferredItem)
            {
                deferredItem.Focus(FocusState.Keyboard);
                return;
            }

            list.Focus(FocusState.Keyboard);
            string? fallbackName = list.SelectedItem is DependencyObject dep
                ? AutomationProperties.GetName(dep)
                : list.SelectedItem?.ToString();
            if (!string.IsNullOrWhiteSpace(fallbackName))
            {
                AccessibilityManager.Instance.Announce(fallbackName, speak: true);
            }
        });
    }
}
