
const net=require('net'),fs=require('fs'),path=require('path');
const wait=t=>new Promise(r=>setTimeout(r,t));
process.chdir(__dirname);
const check=()=>fs.readFileSync('check.txt','utf8');
(async()=>{
  for(let i=0;i<60&&!check().includes('ready ');i++)await wait(250);
  const m=check().match(/ready (\S+) (\d+)/);
  if(!m)throw Error(check());
  const s=net.connect(+m[2],m[1]);s.setTimeout(3000,()=>s.destroy());
  s.on('connect',()=>s.write('GET /info RTSP/1.0\r\nCSeq: 1\r\nUser-Agent: LumaCastCheck\r\n\r\n'));
  let received=Buffer.alloc(0);
  s.on('data',data=>{
    received=Buffer.concat([received,data]);
    if(received.includes('bplist00'))s.end();
  });
  await new Promise(resolve=>s.on('close',resolve));
  console.log('RTSP',received.toString('latin1').split('\r\n')[0].slice(0,30),'plist',received.includes('bplist00'),'receiver name',received.includes('LumaCast'));
  if(!received.includes('bplist00'))process.exitCode=1;
  for(let i=0;i<30&&!check().includes('Approval UI OK');i++)await wait(100);
  const label=check().match(/^name (LumaCastCheck \d{4})/m);
  if(!label||!received.includes(label[1])||!check().includes('Approval UI OK'))throw Error("label mismatch");
  console.log("Matching RTSP receiver name and PC label",label[1]);
})().catch(err=>{console.error(err.message);process.exit(1)});