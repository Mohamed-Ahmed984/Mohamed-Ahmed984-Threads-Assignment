# TableBooking

Mohamed Ahmed

Many customers could pass the same check before either counter changed. One lock now protects the check and both updates. In every final run, booked plus available equals five.

## Before

```text
Booked=39, TablesLeft=-34
Booked=39, TablesLeft=-32
Booked=38, TablesLeft=-34
```

## After

```text
Booked=5, TablesLeft=0
Booked=5, TablesLeft=0
Booked=5, TablesLeft=0
```
