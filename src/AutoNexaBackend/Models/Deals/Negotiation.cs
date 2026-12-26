using System;
using System.Collections.Generic;
using AutoNexaBackend.Exceptions;
// Negotiation: rounds of dealer quotes for one deal (aggregation of Quote).
namespace AutoNexaBackend.Models.Deals
{
    public class Negotiation
    {
        // 1) Fields
        private int negotiationId;
        private int dealId;
        private List<Quote> quotes; // aggregation: quotes exist independently
        private int roundNumber;
        private string status;
        private DateTime lastUpdated;

        // 2) Properties
        public int NegotiationId { get { return negotiationId; } set { negotiationId = value; } }
        public int DealId { get { return dealId; } set { dealId = value; } }
        public int RoundNumber { get { return roundNumber; } set { roundNumber = value; } }
        public string Status { get { return status; } set { status = value; } }
        public DateTime LastUpdated { get { return lastUpdated; } set { lastUpdated = value; } }

        // 3) Constructors
        public Negotiation()
        { quotes = new List<Quote>(); roundNumber = 1; status = "In Progress"; lastUpdated = DateTime.Now; }
        public Negotiation(int negotiationId, int dealId)
        {
            this.negotiationId = negotiationId; this.dealId = dealId;
            quotes = new List<Quote>(); roundNumber = 1; status = "In Progress"; lastUpdated = DateTime.Now;
        }

        // 4) Methods
        public void AddQuote(Quote quote) { quotes.Add(quote); lastUpdated = DateTime.Now; }
        public Quote? GetBestQuote()
        {
            Quote? best = null;
            foreach (Quote q in quotes)
                if (q.IsValid() && (best == null || q.QuotedPrice < best.QuotedPrice)) best = q;
            return best;
        }
        public void MakeCounterOffer(decimal targetPrice)
        { roundNumber++; lastUpdated = DateTime.Now; }
        public void AcceptBestQuote()
        {
            Quote? best = GetBestQuote();
            if (best == null) throw new GroupNotFullException("No valid quote to accept yet.");
            best.Accept(); status = "Agreed"; lastUpdated = DateTime.Now;
        }
        public List<Quote> GetAllQuotes() { return new List<Quote>(quotes); }
    }
}
