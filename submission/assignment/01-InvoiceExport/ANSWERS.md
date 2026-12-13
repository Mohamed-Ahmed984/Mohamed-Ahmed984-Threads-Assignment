# InvoiceExport

Mohamed Ahmed

Blocking file access and sequential delays kept every order waiting. ExportAllPendingAsync starts all five exports and awaits each task. Each export still loads the order, reads its customer, then writes the invoice. All five files matched byte for byte.

## Before

```text
Starting invoice export...
Customer files: ./InvoiceExport/bin/Debug/net10.0/Data
Invoice output: ./invoices

Wrote ./invoices/invoice-1001.txt
Wrote ./invoices/invoice-1002.txt
Wrote ./invoices/invoice-1003.txt
Wrote ./invoices/invoice-1004.txt
Wrote ./invoices/invoice-1005.txt
Export finished in 5.8 s
```

## After

```text
Starting invoice export...
Customer files: ./InvoiceExport/bin/Debug/net10.0/Data
Invoice output: ./invoices

Wrote ./invoices/invoice-1004.txt
Wrote ./invoices/invoice-1002.txt
Wrote ./invoices/invoice-1005.txt
Wrote ./invoices/invoice-1001.txt
Wrote ./invoices/invoice-1003.txt
Export finished in 1.8 s
```
