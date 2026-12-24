using System.Windows;
using System.Windows.Controls;
using NERP.Desktop.Core.ViewModels;

namespace NERP.Desktop.Wpf.Views;

public partial class AdminApprovalView : UserControl
{
    public AdminApprovalView()
    {
        InitializeComponent();
    }

    private void OnNewUserPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is AdminApprovalTabViewModel vm && sender is PasswordBox pb)
            vm.NewUserPassword = pb.Password;
    }

    private void OnCurrentPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is AdminApprovalTabViewModel vm && sender is PasswordBox pb)
            vm.CurrentPassword = pb.Password;
    }

    private void OnNewPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is AdminApprovalTabViewModel vm && sender is PasswordBox pb)
            vm.NewPassword = pb.Password;
    }

    private void OnConfirmNewPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is AdminApprovalTabViewModel vm && sender is PasswordBox pb)
            vm.ConfirmNewPassword = pb.Password;
    }
}
