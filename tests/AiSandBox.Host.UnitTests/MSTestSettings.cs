// Host keeps its logger in the process-wide Log.Logger: with parallel hosts all log lines go to the file of the host
// that started last.
[assembly: DoNotParallelize]
