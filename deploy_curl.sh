#!/bin/bash
set -e

FTP_SERVER="ftp://baroque.dathost.net:21"
FTP_USER="67fd3fd5caae0fdc8408ff64"
FTP_PASS="iyoGJKy0aEQ"
LOCAL_DIR="/home/evan/projects/Garden-inventory/bin/Release/plugins/InventorySimulator"
REMOTE_DIR="/addons/counterstrikesharp/plugins/InventorySimulator"

echo "Deploying to DatHost..."

# Create directory using curl (ignore error if it exists)
curl -s -u "$FTP_USER:$FTP_PASS" -Q "MKD $REMOTE_DIR" "$FTP_SERVER/" || true

# Upload all files in LOCAL_DIR
for file in "$LOCAL_DIR"/*; do
  if [ -f "$file" ]; then
    filename=$(basename "$file")
    echo "Uploading $filename..."
    curl -T "$file" -u "$FTP_USER:$FTP_PASS" "$FTP_SERVER$REMOTE_DIR/$filename"
  fi
done

# Upload lang directory if it exists
if [ -d "$LOCAL_DIR/lang" ]; then
  curl -s -u "$FTP_USER:$FTP_PASS" -Q "MKD $REMOTE_DIR/lang" "$FTP_SERVER/" || true
  for file in "$LOCAL_DIR/lang"/*; do
    if [ -f "$file" ]; then
      filename=$(basename "$file")
      echo "Uploading lang/$filename..."
      curl -T "$file" -u "$FTP_USER:$FTP_PASS" "$FTP_SERVER$REMOTE_DIR/lang/$filename"
    fi
  done
fi

echo "Deployment complete!"
