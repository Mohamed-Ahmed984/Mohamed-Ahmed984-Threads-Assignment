# Lock scope

In FridayNightBooking, locking only the decrement would still let two customers see the last table. Check and update belong together. For MenuViewCounter only one integer changes, so an atomic increment is enough.

[Monitor operations](https://learn.microsoft.com/dotnet/api/system.threading.monitor)
