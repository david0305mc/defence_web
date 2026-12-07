export const SAVE_KEY='verdant-keep-save-v1', BACKUP_KEY=SAVE_KEY+'-backup';
export const MIGRATION_BACKUP_KEY=SAVE_KEY+'-before-tower-limits',RESET_KEY=SAVE_KEY+'-reset';

// The storage provider is deliberately lazy: test mode never even opens storage.
export function createSaveStore({enabled=true,storage=()=>globalThis.localStorage,validate=()=>{},revision=()=>globalThis.crypto.randomUUID()}={}) {
  let loaded=false,sessionRevision=null;
  function resetRecord(store){const raw=store.getItem(RESET_KEY);if(!raw)return null;const record=JSON.parse(raw);if(!record||typeof record.revision!=='string'||!record.revision||record.saved?.resetRevision!==record.revision)throw Error('초기화 기록을 읽지 못했습니다.');validate(record.saved);return record;}
  function guard(store){const record=resetRecord(store);if(!loaded){sessionRevision=record?.revision??null;loaded=true;}if((record?.revision??null)!==sessionRevision)throw Error('다른 탭에서 왕국을 초기화했습니다. 새로고침해 주세요.');return record;}
  return {
    preserveMigration(saved){if(!enabled)return false;const store=storage();if(guard(store))return true;if(!store.getItem(MIGRATION_BACKUP_KEY))store.setItem(MIGRATION_BACKUP_KEY,JSON.stringify(saved));return true;},
    migrationBackup(){if(!enabled)return null;const store=storage();return resetRecord(store)?null:store.getItem(MIGRATION_BACKUP_KEY);},
    load(){
      if(!enabled)return {saved:null,warning:''};
      let warning='',record;
      try{record=resetRecord(storage());sessionRevision=record?.revision??null;loaded=true;}catch{return {saved:null,warning:'초기화 기록을 읽지 못했습니다. 이전 진행은 자동으로 불러오지 않습니다.'};}
      for(const key of [SAVE_KEY,BACKUP_KEY])try{const raw=storage().getItem(key);if(raw){const saved=JSON.parse(raw);if(record&&saved.resetRevision!==record.revision)continue;validate(saved);return {saved,warning};}}catch{warning='저장 파일을 읽지 못해 이전 백업을 확인했습니다.';}
      return {saved:record?.saved??null,warning};
    },
    save(serialize){
      if(!enabled)return false;
      const store=storage(),record=guard(store),saved=serialize();if(record)saved.resetRevision=record.revision;
      const raw=JSON.stringify(saved),old=store.getItem(SAVE_KEY);if(old){let matches=!record;try{if(record)matches=JSON.parse(old).resetRevision===record.revision;}catch{}if(matches)store.setItem(BACKUP_KEY,old);}
      store.setItem(SAVE_KEY,raw);return true;
    },
    reset(serialize){
      if(!enabled)return false;const saved=serialize();validate(saved);const store=storage(),token=revision();saved.resetRevision=token;const raw=JSON.stringify(saved);
      // One atomic write commits the reset and prevents stale backups/tabs from reviving progress.
      store.setItem(RESET_KEY,JSON.stringify({revision:token,saved}));sessionRevision=token;loaded=true;
      try{store.setItem(SAVE_KEY,raw);store.setItem(BACKUP_KEY,raw);store.removeItem(MIGRATION_BACKUP_KEY);return {cleanupPending:false};}catch{return {cleanupPending:true};}
    }
  };
}
