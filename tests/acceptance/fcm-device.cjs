// Actual FCM on the explicitly selected physical Android. No direct FCM bypass transport.
const C=require('./common.cjs'),{execFileSync}=require('node:child_process');
const adb=process.env.ADB||'C:/Users/Nguyen Phi Duy/AppData/Local/Android/sdk/platform-tools/adb.exe';
const serial=C.config.mobile.serial,pkg='vn.bizconnect.bizconnect_mobile';
function a(...args){try{return execFileSync(adb,['-s',serial,...args],{encoding:'utf8',timeout:20000,stdio:['pipe','pipe','pipe']});}catch(e){if(args[0]==='shell'&&args[1]==='pidof'&&e.status===1)return '';throw e;}}
const wait=ms=>new Promise(r=>setTimeout(r,ms));
function snapshot(name){a('shell','uiautomator','dump','/sdcard/bizconnect-fcm.xml');const xml=a('shell','cat','/sdcard/bizconnect-fcm.xml');C.fs.writeFileSync(C.path.join(C.output,name+'.xml'),xml);return xml;}
function appNotices(){const raw=a('shell','dumpsys','notification','--noredact');return raw.split(/(?=NotificationRecord\()/).filter(x=>x.includes('pkg='+pkg)).map(x=>x.slice(0,5000));}
function hasTag(id){const tag=id.replaceAll('-','');return appNotices().some(x=>x.includes('tag='+tag));}
let sender,receiver,company,connection,conversation;
async function setup(){
  C.requireThat(a('get-state').trim()==='device','Device not authorized');
  sender=await C.business();receiver=await C.login('receiver');
  const access=await C.request('GET','/iam/api/accounts/me/company-access',undefined,receiver.token);C.requireThat(access.status===200,'Receiver access failed');company=access.json.scopeId;
  const rows=await C.request('GET','/b2b-networking/api/companies/'+sender.companyId+'/b2b/connections?page=1&pageSize=100&messaging=true',undefined,sender.token);
  const pair=rows.json?.items?.find(x=>x.status==='CONNECTED'&&[x.companyAId,x.companyBId].includes(company));C.requireThat(pair,'No connected demo pair');connection=pair.connectionId;
  const chat=await C.request('GET','/b2b-networking/api/companies/'+sender.companyId+'/b2b/connections/'+connection+'/conversation',undefined,sender.token);C.requireThat(chat.status===200&&chat.json?.conversationId,'No existing conversation');conversation=chat.json.conversationId;
}
async function send(phase){
  const before=await C.request('GET','/notification/api/notifications/me?page=1&pageSize=100',undefined,receiver.token);C.requireThat(before.status===200,'Receiver inbox unavailable');const existing=new Set(before.json.items.map(x=>x.notificationId));
  const text='[ACCEPTANCE FCM '+C.runId+'] '+phase+' '+Date.now();const startedAt=new Date().toISOString();
  const sent=await C.request('POST','/b2b-networking/api/companies/'+sender.companyId+'/b2b/conversations/'+conversation+'/messages',{messageType:'TEXT',content:text},sender.token);
  C.requireThat(sent.status===201&&sent.json?.messageId,'Test message send failed: '+sent.status);
  const until=Date.now()+45000;let notification;
  while(Date.now()<until){const r=await C.request('GET','/notification/api/notifications/me?page=1&pageSize=100',undefined,receiver.token);notification=r.json?.items?.find(x=>!existing.has(x.notificationId)&&x.topicCode==='B2B_MESSAGE'&&x.objectId===connection);if(notification)break;await wait(700);}
  C.requireThat(notification,'No new correlated receiver notification within 45 seconds');
  return {phase,startedAt,messageId:sent.json.messageId,notificationId:notification.notificationId,connectionId:connection,conversationId:conversation,receiverCompanyId:company,marker:text};
}
async function observeSystem(sent){const until=Date.now()+45000;while(Date.now()<until){if(hasTag(sent.notificationId))return {...sent,systemNotificationMatched:true,observedAt:new Date().toISOString()};await wait(800);}const e=new Error('FCM notification tag was not observed in Android notification service');e.evidence=sent;throw e;}
(async()=>{
  await setup();
  if(process.argv.includes('--foreground')){
    await C.test('MOB-06','fcm-device-foreground','Native Firebase receiver receives a real message while BizConnect is foreground',async()=>{
      const ui=snapshot('fcm-foreground-before');C.requireThat(ui.includes('Xóa lịch sử trò chuyện'),'Expected test conversation foreground');
      const pid=a('shell','pidof',pkg).trim();C.requireThat(pid,'App process missing');
      const sent=await send('foreground'),start=Date.parse(sent.startedAt)/1000;
      const until=Date.now()+45000;let lines=[];
      while(Date.now()<until){const logs=a('logcat','-d','--pid='+pid,'-v','epoch','-t','2000');lines=logs.split(/\r?\n/).filter(line=>/FLTFireMsgReceiver: broadcast received for message/.test(line)&&Number(line.trim().split(/\s+/)[0])>=start);if(lines.length)break;await wait(800);}
      C.requireThat(lines.length>0,'No fresh native Firebase receiver broadcast observed in the foreground app process');
      return {...sent,pid,receiverLogLines:lines,note:'Controlled single-message time-window correlation of native FCM receipt. Does not assert a system popup or instrument the Dart onMessage callback.'};
    });
    await C.closeSessions();return;
  }
  if(!process.argv.includes('--terminated')){
  await C.test('MOB-02','fcm-device','New Android app is authenticated and has opted into push',async()=>{
    const xml=snapshot('fcm-opt-in');C.requireThat(xml.includes('Đang nhận thông báo trên điện thoại này.'),'Device is not opted into push');
    const permission=a('shell','dumpsys','package',pkg);C.requireThat(/POST_NOTIFICATIONS: granted=true/.test(permission),'Android notification permission not granted');
    return {accountFixture:'receiver demo b2',package:pkg,pushOptInObserved:true,postNotificationsGranted:true,note:'Existing authenticated device session; not an automated password-login assertion.'};
  });
  await C.test('MOB-07','fcm-device','Real FCM is displayed while the app is background',async()=>{a('shell','input','keyevent','3');await wait(1000);const sent=await send('background');const evidence=await observeSystem(sent);C.fs.writeFileSync(C.path.join(C.output,'fcm-background.json'),JSON.stringify(evidence,null,2));return evidence;});
  }
  await C.test('MOB-08','fcm-device-terminated','Real FCM is displayed after the app background process is terminated',async()=>{
    a('shell','input','keyevent','3');a('shell','am','kill',pkg);await wait(1500);const before=a('shell','pidof',pkg).trim();
    if(before)C.blocked('Android retained the app process after am kill; cannot claim terminated-state delivery');
    const sent=await send('terminated');const evidence=await observeSystem(sent);C.fs.writeFileSync(C.path.join(C.output,'fcm-terminated.json'),JSON.stringify(evidence,null,2));return {...evidence,processAbsentBeforeSend:true,note:'am kill in background, not Android force-stop; FCM may start its background handler process.'};
  });
  await C.closeSessions();
})().catch(async e=>{console.error('FCM device harness: '+e.message);await C.closeSessions();process.exitCode=1;});
