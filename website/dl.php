<?php
// LyrAh download endpoint: downloads are direct again (no gate form).
// Counts the download in the shared counter, then redirects to the
// current versioned build zip.

$zipUrl = 'https://lyrah.ahmrah.tech/download/LyrAh-v1.5.0-win-x64.zip';

// Increment the shared download counter (same logic as get.php / dl-count.php).
$dataFile = __DIR__ . '/dl-count.dat.php';
$lockFile = __DIR__ . '/dl-count.lock';

$lock = fopen($lockFile, 'c');
if ($lock) {
    flock($lock, LOCK_EX);
}

$count = 0;
if (is_file($dataFile)) {
    $lines = file($dataFile, FILE_IGNORE_NEW_LINES | FILE_SKIP_EMPTY_LINES);
    if ($lines) {
        foreach ($lines as $line) {
            $line = trim($line);
            if (is_numeric($line)) {
                $count = (int) $line;
            }
        }
    }
}
$count++;

$tmp = $dataFile . '.tmp';
file_put_contents($tmp, "<?php exit; ?>\n" . $count . "\n");
rename($tmp, $dataFile);

if ($lock) {
    flock($lock, LOCK_UN);
    fclose($lock);
}

header('Location: ' . $zipUrl, true, 302);
exit;
