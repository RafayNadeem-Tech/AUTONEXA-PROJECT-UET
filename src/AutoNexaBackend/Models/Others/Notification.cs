using System;
using AutoNexaBackend.Enums;
using AutoNexaBackend.Models.Deals;
// Notification: a message sent to one user inside the app.
namespace AutoNexaBackend.Models.Others
{
    public class Notification
    {
        // 1) Fields
        private int notificationId;
        private int userId;
        private string message;
        private NotificationType type;
        private DateTime sentDate;
        private bool isRead;

        // 2) Properties
        public int NotificationId { get { return notificationId; } set { notificationId = value; } }
        public int UserId { get { return userId; } set { userId = value; } }
        public string Message { get { return message; } set { message = value; } }
        public NotificationType Type { get { return type; } set { type = value; } }
        public DateTime SentDate { get { return sentDate; } set { sentDate = value; } }
        public bool IsRead { get { return isRead; } set { isRead = value; } }

        // 3) Constructors
        public Notification() { message = ""; sentDate = DateTime.Now; isRead = false; }
        public Notification(int notificationId, int userId, string message, NotificationType type)
        {
            this.notificationId = notificationId; this.userId = userId;
            this.message = message; this.type = type; sentDate = DateTime.Now; isRead = false;
        }

        // 4) Methods. DatabaseHelper saves it; the model holds no SQL.
        public void Send() { sentDate = DateTime.Now; }
        public void MarkAsRead() { isRead = true; }
        public static void NotifyDealMembers(GroupDeal deal, string message)
        {
            // One notification object per buyer in the deal.
            foreach (Booking b in deal.GetBookings())
            {
                if (b.Buyer != null)
                {
                    Notification n = new Notification(0, b.Buyer.UserId, message, NotificationType.DealUpdate);
                    n.Send();
                }
            }
        }
    }
}
