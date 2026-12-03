using System;
using MathTutor.WinUI.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace MathTutor.WinUI.Navigation;

internal static class VerticalListNavigation
{
    public static void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (sender is not ListView list ||
            e.Key is not (VirtualKey.Up or VirtualKey.Down or VirtualKey.PageUp or VirtualKey.PageDown or VirtualKey.Home or VirtualKey.End))
            return;

        if (list.Items.Count == 0)
            return;

        // No interceptar flechas cuando el foco está en un control del encabezado (ListView.Header).
        var focused = list.XamlRoot is not null
            ? FocusManager.GetFocusedElement(list.XamlRoot) as DependencyObject
            : null;
        if (!IsFocusInsideListViewItem(focused, list))
            return;

        e.Handled = true;
        int current = Math.Clamp(list.SelectedIndex, 0, list.Items.Count - 1);
        int index = e.Key switch
        {
            VirtualKey.Up => Math.Max(0, current - 1),
            VirtualKey.Down => Math.Min(list.Items.Count - 1, current + 1),
            VirtualKey.PageUp => Math.Max(0, current - 5),
            VirtualKey.PageDown => Math.Min(list.Items.Count - 1, current + 5),
            VirtualKey.Home => 0,
            VirtualKey.End => list.Items.Count - 1,
            _ => current
        };

        if (index == current)
        {
            string edgeMsg = current == 0 ? "Inicio de la lista." : "Fin de la lista.";
            AccessibilityManager.Instance.Announce(edgeMsg, speak: true);
            return;
        }

        list.SelectedIndex = index;
        list.ScrollIntoView(list.SelectedItem);

        if (e.Key is VirtualKey.PageUp or VirtualKey.PageDown or VirtualKey.Home or VirtualKey.End)
        {
            string? targetName = list.SelectedItem is DependencyObject depTarget
                ? AutomationProperties.GetName(depTarget)
                : list.SelectedItem?.ToString();
            string posMsg = string.IsNullOrWhiteSpace(targetName)
                ? $"Elemento {index + 1} de {list.Items.Count}."
                : $"Elemento {index + 1} de {list.Items.Count}: {targetName}";
            AccessibilityManager.Instance.Announce(posMsg, speak: true);
        }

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

    private static bool IsFocusInsideListViewItem(DependencyObject? element, ListView list)
    {
        while (element is not null && !ReferenceEquals(element, list))
        {
            if (element is ListViewItem)
                return true;
            element = VisualTreeHelper.GetParent(element);
        }
        return false;
    }
}
