using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class ReferralDto : DtoBase
{
    public string ReferralCode { get; set; } public int ReferredUsers { get; set; }
    public string BenefitStatus { get; set; } public string InviteText { get; set; }
}
