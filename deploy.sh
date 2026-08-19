#!/bin/bash
set -e

FTP_SERVER="ftp://baroque.dathost.net:21"
FTP_USER="67fd3fd5caae0fdc8408ff64"
FTP_PASS="iyoGJKy0aEQ"
LOCAL_DIR="/home/evan/projects/Garden-inventory/bin/Release/plugins/InventorySimulator"
REMOTE_DIR="/addons/counterstrikesharp/plugins/InventorySimulator"

echo "Deploying to DatHost..."

# Create directory using curl (ignore error if it exists)
curl -s -u "$FTP_USER:$FTP_PASS" -X MKD "$FTP_SERVER$REMOTE_DIR" || true

# Upload files using lftp
lftp -c "
open $FTP_SERVER
user $FTP_USER $FTP_PASS
mirror -R $LOCAL_DIR $REMOTE_DIR
"
echo "Deployment complete!"
