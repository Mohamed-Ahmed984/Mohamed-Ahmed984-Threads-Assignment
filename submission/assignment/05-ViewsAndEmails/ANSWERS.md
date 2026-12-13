# ViewsAndEmails

Mohamed Ahmed

The original workers raced on queue storage and duplicate keys. AddOrUpdate counts atomically. A BlockingCollection gives each job to one consumer and CompleteAdding ends consumption after draining. A safe collection alone cannot make a separate check and dequeue atomic.

## Before

```text
Unhandled exception. System.IndexOutOfRangeException: Index was outside the bounds of the array.
Unhandled exception. System.ArgumentException: Destination array was not long enough. Check the destination index, length, and the array's lower bounds. (Parameter 'destinationArray')
Unhandled exception. System.ArgumentException: An item with the same key has already been added. Key: koshary-bowl
```

## After

```text
Views expected=50000, actual=50000
Email jobs placed=20, unique sent=20, total sends=20
Views expected=50000, actual=50000
Email jobs placed=20, unique sent=20, total sends=20
Views expected=50000, actual=50000
Email jobs placed=20, unique sent=20, total sends=20
```
