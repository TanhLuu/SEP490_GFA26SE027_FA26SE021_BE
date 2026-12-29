cd /root/SEP490*BE
pg(){ docker compose exec -T postgres bash /run/demo-config/run sh -c "$1" </dev/null 2>&1 | grep -vE '^(WARNING|DETAIL|HINT|NOTICE)'; }
sql(){ printf '%s\n' "$2" | docker compose exec -T postgres bash /run/demo-config/run sh -c "psql -U \"\$POSTGRES_USER\" -d $1 -qAt -F' '" 2>&1 | grep -vE '^(WARNING|DETAIL|HINT|NOTICE)'; }
DEM="set default_transaction_read_only=on; select count(*), coalesce(sum((xpath('/row/c/text()', query_to_xml(format('select count(*) as c from %I.%I', schemaname, tablename), false, true, '')))[1]::text::bigint),0) from pg_tables where schemaname not in ('pg_catalog','information_schema');"
echo "DIỄN TẬP KHÔI PHỤC 9 DATABASE - $(TZ=Asia/Ho_Chi_Minh date '+%F %T') (giờ VN)"
echo "Phiên bản collation đang ghi của từng database (hệ điều hành: 2.41):"
sql postgres "select datname, coalesce(datcollversion,'-') from pg_database order by 1;"
dat=0
for db in iam_db platform_tenant_db company_membership_db community_event_db b2b_networking_db billing_payment_db notification_db insights_audit_db ai_db; do
  tam=bizconnect_restore_ev_${db%_db}
  [ -z "$(sql postgres "select 1 from pg_database where datname='$tam';")" ] || { echo "$tam đã có sẵn, bỏ qua"; continue; }
  f=$(docker compose exec -T database-backup sh -c "ls -t /backups/$db/*.dump | head -1" </dev/null)
  t0=$(date +%s.%N)
  pg "createdb -U \"\$POSTGRES_USER\" -T template0 $tam"
  docker compose exec -T database-backup python3 /opt/backup/backup.py restore --config /run/bizconnect-backup/config.json --archive "$f" --target-database $tam --confirm-target $tam --apply </dev/null > /tmp/ev_restore.log 2>&1; rc=$?
  t1=$(date +%s.%N)
  g=$(sql $db "$DEM"); k=$(sql $tam "$DEM")
  printf '%-24s %-38s gốc: %-16s khôi phục: %-16s %5.1f giây  mã %s  %s\n' "$db" "$(basename "$f")" "$g" "$k" "$(echo "$t1 $t0" | awk '{print $1-$2}')" "$rc" "$([ $rc = 0 ] && [ "${g% *}" = "${k% *}" ] && echo KHỚP_SỐ_BẢNG || echo KHÔNG_KHỚP)"
  [ $rc = 0 ] || tail -3 /tmp/ev_restore.log
  [ $rc = 0 ] && dat=$((dat+1))
  pg "dropdb -U \"\$POSTGRES_USER\" $tam"
done
rm -f /tmp/ev_restore.log
echo "Khôi phục được $dat/9 database. Database tạm còn lại: $(sql postgres "select count(*) from pg_database where datname like 'bizconnect_restore%';")"
echo "(gốc / khôi phục: số bảng, tổng số dòng; bản gốc vẫn đang chạy nên có thể có thêm vài dòng sau lúc sao lưu)"
