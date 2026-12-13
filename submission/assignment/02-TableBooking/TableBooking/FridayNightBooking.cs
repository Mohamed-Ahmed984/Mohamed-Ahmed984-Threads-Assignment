namespace TableBooking;

public sealed class FridayNightBooking
{
    private readonly object gate = new();
    public int TablesLeft { get; private set; } = 5;
    public int Booked { get; private set; }

    public void Book(string customerName)
    {
        lock (gate)
        {
            if (TablesLeft <= 0)
                return;

            TablesLeft--;
            Booked++;
            Console.WriteLine($"{customerName} booked a table. Left={TablesLeft}");
        }
    }
}
