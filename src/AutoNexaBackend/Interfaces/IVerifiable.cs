using System;
// IVerifiable: contract for Buyer and Dealer.
// Both must prove who they are, but each checks in its own way.
namespace AutoNexaBackend.Interfaces
{
    public interface IVerifiable
    {
        // Properties: verification state shown on screen.
        string VerificationStatus { get; }
        DateTime? VerifiedOn { get; }

        // Method: run the checks. True only if all checks pass.
        bool Verify();
    }
}
