# Order processing

From OrderProcessing run `dotnet run -- phase1`, replacing phase1 with phase2, phase3, phase4 or all. No argument opens the menu. Use `dotnet run -- experiments` separately for the two checkout comparisons and the broken/fixed email demos. This keeps demo messages out of the main run. Cancel with Ctrl+C or add `--cancel-after 8800`.

## Design

Program owns cancellation. Each phase resets bin/Debug/net10.0/Data. Shared contains models, exceptions, the thread-aware Log, step timings in Delay, DataFiles paths, DataSeeder and JsonFileStore. Customers, products, coupons and incoming_orders start seeded. Orders, payments, emails and email_retry start empty. Files are UTF-8 arrays with camelCase keys and text enums.

ReadAsync returns an empty list for a missing file and reports corrupt JSON by file name. UpdateAsync holds a per-file semaphore around reading, editing and replacing the file. A temporary file in the same directory keeps partial writes away from readers. This protects one running process, with no cross-file transaction. Synchronous comparisons use Read and Update. Phase 2 writes invoice text and a report under invoices and reports.

- Phase 1 repositories load entities and upsert orders. OrderValidator stops at the first failed rule. The Sync classes reproduce those reads with blocking waits.
- Phase 2 uses RaceConditionDemo to reproduce stale stock, PricingService for amounts and OrderPricer for call order. OrderProcessorV2 tracks each reservation. The runner handles faults, releases held items and continues. InvoiceGenerator renders invoices. ReportGenerator summarizes completed sales.
- Phase 3 injects CustomerService, InventoryService, PricingService, PaymentGateway, OrderRepository and EmailService into OrderProcessor. Inventory checks the entire basket before decrementing. A failed save after capture requires a refund and release. Email failures go to retry without changing payment status.
- Phase 4 uses CustomerDashboardService, ShippingQuoteService with three carriers, and Scale for scoring and resends. Each runner coordinates its own phase.

## Measurements

One local run. Times vary with simulated latency. Threads are distinct IDs observed during steps, except the CPU loops which count actual workers. Pool is the thread pool size at the end, not the number of active tasks.

| Operation | Seconds | Threads | Pool |
|---|---:|---:|---:|
| Sync validation |34.432|1|1|
| Async validation only |34.575|4|4|
| Async including saves |52.744|4|4|
| Sequential pricing |4.989|3|4|
| Concurrent pricing |3.476|2|4|
| Concurrent validation and processing |17.657|6|6|
| Sync checkout, 10 orders |11.052|10|3|
| Async checkout, 10 orders |10.282|4|4|
| Dashboard 3 |0.808|3|5|
| Dashboard 99 |0.779|2|5|
| Quotes 1 to 5 |1.128 / 0.972 / 1.151 / 1.107 / 1.056|3 / 2 / 3 / 4 / 3|5|
| Sequential scoring |6.786|1|4|
| Parallel scoring |0.892|9|9|
| 30 resends |8.051|5|9|

## Phase 1

1. Sequential awaits still add up all the delays. Only the async run saves each order, adding about 18 seconds. Both validation passes alone took about 34.5 s.
2. A continuation can resume on a different pool worker. Customer #1 executed at 12:44:02.056 on thread 9. The next product lookup started at 12:44:02.439 on thread 4.
3. Delay uses a timer and releases the worker. Sleep occupies it.
4. Task<T> lets the caller await a value, exception or cancellation without blocking.
5. ReadAllText blocks its caller. The async form lets the caller yield. Whether a worker handles the underlying file read depends on the OS and runtime.

15 validated, 5 rejected. [Validation output](screenshots/p1.png)

## Phase 2

1. Calling an async method starts work. Await observes completion. Starting discount and shipping before awaiting either lets independent waits overlap. Even with pricing and invoices, concurrent processing took less than sequential validation.
2. Tasks represent work. A timer needs no dedicated waiting thread.
3. BlockingDemo holds its thread until the delay finishes. Result and Wait can deadlock a captured context or starve a pool.
4. An unobserved exception stays on its faulted task and may surface later through UnobservedTaskException.
5. Task.Run moves CPU rendering off the caller. Wrapping the asynchronous database delays would waste scheduling work.
6. Task represents completion. Task<T> also produces a value.
7. A monitor must be exited by its owning thread. Await can resume on another thread. SemaphoreSlim supports asynchronous entry.
8. Both stale readers saw one keyboard. Serializing only the final write still sold two. Protecting the full check and decrement allowed one reservation. Both runs ended at zero.

20 unique orders, 13 completed, 6 rejected and #7 faulted. USB-C Hub led with 5 units. [Race and report](screenshots/p2.png)

## Phase 3

Both comparison batches completed 8 and rejected 2. Async does not shorten a remote call. It frees workers while other requests wait. A thousand dedicated threads would consume stacks and incur scheduling overhead. Async lets database, file and network work share a smaller pool. The comparison also includes overlapping price calls.

The full run completed 11, rejected 6, failed payment for 5 and 8, and refunded 13. There were 13 payment records, 10 sent emails and one retry entry. Order 3 succeeded on attempt 3. Order 17 exhausted four attempts.

FireDemo returned while mail was still pending. Exiting then could lose it. A separate observer caught the late exception. The fixed method awaits sending, so its caller sees failure. Await required effects. Background work needs an owner that observes failures and handles shutdown. An async void method gives no task to the caller. Event handlers sometimes require void and should handle exceptions locally.

[Checkout and retries](screenshots/p3.png) · [Experiments](screenshots/experiments.png)

## Phase 4

1. WhenEach yields completions in arrival order without a manual search. WhenAll joins four dashboard loads. WhenEach also lets quotes skip early failures. Parallel.ForEach distributes CPU work and Parallel.ForEachAsync caps concurrent sends at four. Awaiting in submission order delays progress and cannot by itself bound running operations.
2. Await usually surfaces one error. Inspecting the combined task's Exception.Flatten().InnerExceptions exposed both missing customer and payments timeout.
3. Losing carriers would keep using resources. A linked token cancels them. The 1.2 s budget gives a flat rate if no winner arrives. Three failures before the deadline give an error. Timing varies, including for #6.
4. Nine cores accelerated independent calculations by 7.61x. Email mostly waits on I/O. Thirty sends at four per batch take eight rounds of about one second.
5. Parallel scoring actually computes on multiple cores. Concurrent checkout mostly overlaps waiting. Both scoring runs found the same 1,005 IDs. Phase 4 emails include 10 checkout messages and 30 distinct test messages.
6. Cancellation at 8,800 ms left 7 finished and 13 pending with reason Cancelled. Five captures were refunded. No stock remained deducted. Cleanup uses an independent token so cancellation cannot interrupt compensation.

[Progress and dashboard](screenshots/p4.png) · [Quotes, fraud and resends](screenshots/scale.png) · [Cancellation](screenshots/cancel.png)

Images show filtered excerpts of actual console logs. Final files are in sample-output. Each fresh run regenerates timestamps, IDs and random delays.
