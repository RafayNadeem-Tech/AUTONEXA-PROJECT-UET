using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class UserDto : DtoBase
{
    public int UserId { get; set; }
    public string FullName { get; set; }
    public string Email { get; set; }
    public string PhoneNumber { get; set; }
    public string Role { get; set; }
    public bool IsEmailVerified { get; set; }
    public bool IsActive { get; set; }
    public string CnicMasked { get; set; }
    public string IdentityStatus { get; set; }
    public string ReferralCode { get; set; }
    public string IdentityText => "Identity: " + FriendlyIdentity +
        (string.IsNullOrWhiteSpace(CnicMasked) ? "" : "  |  CNIC " + CnicMasked);
    public string FriendlyIdentity => IdentityStatus switch
    {
        "Verified" => "CNIC reviewed by Admin (not NADRA)",
        "Pending" => "CNIC submitted, Admin review pending",
        "Rejected" => "CNIC rejected, submit again",
        _ => "CNIC not submitted"
    };
    public string StatusText => (IsActive ? "Active" : "Deactivated") + "  |  " +
        (IsEmailVerified ? "Email verified" : "Email NOT verified");
    public string RoleText => Role + "  |  " + Email;
    // Segregated Admin lists: Verify only for Pending, never again
    // for Verified people. Reject/Unverify stays available.
    public bool CanVerifyIdentity => IdentityStatus == "Pending";
    public bool CanRejectIdentity => IdentityStatus is "Pending" or "Verified";
    public string RejectIdentityText => IdentityStatus == "Verified"
        ? "Unverify Identity" : "Reject Identity";
}
