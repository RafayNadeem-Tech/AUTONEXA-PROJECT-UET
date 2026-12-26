using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class AgreementDto : DtoBase
{
    public string AgreementId { get; set; } public string AgreementText { get; set; }
}
